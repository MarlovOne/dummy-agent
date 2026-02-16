using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using DummyAgent.Core.AgentFramework;
using DummyAgent.Core.Authentication;
using DummyAgent.Core.MultiAgent;
using DummyAgent.Core.MultiAgent.Agents;
using DummyAgent.Core.Orchestration;
using DummyAgent.Plugins;

namespace DummyAgent.Core;

/// <summary>
/// Holder class for AIAgent and IChatClient to enable DI registration as a reference type.
/// </summary>
internal sealed record AgentClientHolder(AIAgent Agent, IChatClient ChatClient);

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddDummyAgentCore(this IServiceCollection services)
    {
        // Register and validate LLM options
        services.AddOptions<LlmOptions>()
            .BindConfiguration(LlmOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<VerifiedQuestionsOptions>()
            .BindConfiguration(VerifiedQuestionsOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // Register verified question registry
        services.AddSingleton(sp =>
        {
            var options = sp.GetRequiredService<IOptions<VerifiedQuestionsOptions>>().Value;
            return new VerifiedQuestionRegistry(options.Path);
        });

        // Register plugins (required by ToolRegistry)
        services.AddDummyAgentPlugins();

        // Register Tool Registry, Thread Manager, and Agent Options Factory
        services.AddSingleton<ToolRegistry>();
        services.AddSingleton<ThreadManager>();
        services.AddSingleton<AgentOptionsFactory>();

        // Register Logging Middleware
        services.AddSingleton<LoggingMiddleware>();

        // Register AIAgent and IChatClient together (chatClient needed by CustomerMemory)
        // Use AgentClientHolder as a reference type wrapper for the pair
        services.AddSingleton(sp =>
        {
            var options = sp.GetRequiredService<IOptions<LlmOptions>>().Value;
            var toolRegistry = sp.GetRequiredService<ToolRegistry>();
            var loggingMiddleware = sp.GetRequiredService<LoggingMiddleware>();

            // First create without context provider to get the chatClient
            var (_, chatClient) = ChatClientFactory.CreateAgentWithClient(
                options,
                AgentOrchestrator.SystemPrompt,
                toolRegistry.GetTools(),
                loggingMiddleware,
                contextProviderFactory: null);

            // Get logger for CustomerMemory
            var loggerFactory = sp.GetRequiredService<ILoggerFactory>();
            var memoryLogger = loggerFactory.CreateLogger<CustomerMemory>();

            // Now create with context provider factory that captures the chatClient and logger
            var (agent, _) = ChatClientFactory.CreateAgentWithClient(
                options,
                AgentOrchestrator.SystemPrompt,
                toolRegistry.GetTools(),
                loggingMiddleware,
                contextProviderFactory: (ctx, ct) =>
                {
                    // Check if serialized state exists (ValueKind.Undefined means no state)
                    var hasState = ctx.SerializedState.ValueKind != System.Text.Json.JsonValueKind.Undefined;
                    return hasState
                        ? new ValueTask<AIContextProvider>(new CustomerMemory(chatClient, ctx.SerializedState, memoryLogger, ctx.JsonSerializerOptions))
                        : new ValueTask<AIContextProvider>(new CustomerMemory(chatClient, memoryLogger));
                });

            return new AgentClientHolder(agent, chatClient);
        });

        // Extract AIAgent from holder
        services.AddSingleton(sp => sp.GetRequiredService<AgentClientHolder>().Agent);

        // Extract IChatClient from holder (for CustomerMemory)
        services.AddSingleton(sp => sp.GetRequiredService<AgentClientHolder>().ChatClient);

        // Register core services
        services.AddSingleton<InMemoryConversationStore>();
        services.AddSingleton<PiiFilter>();
        services.AddScoped<IntentResolver>();
        services.AddScoped<HandoffService>();

        // Register authentication service
        services.AddSingleton<IAuthenticationService, InMemoryAuthenticationService>();

        // Register orchestrator (single-agent by default)
        services.AddScoped<IOrchestrator, AgentOrchestrator>();

        return services;
    }

    /// <summary>
    /// Adds multi-agent orchestration with handoff workflow support.
    /// Call after AddDummyAgentCore() and before Build().
    /// This replaces the default single-agent orchestrator with a multi-agent workflow.
    /// </summary>
    public static IServiceCollection AddMultiAgentOrchestration(this IServiceCollection services)
    {
        // Register VerifyCredentialsTool (used by AuthAgent)
        services.AddSingleton<VerifyCredentialsTool>();

        // Register ChatHistoryStore for multi-turn conversation memory
        services.AddSingleton<ChatHistoryStore>();

        // Register agent definitions
        services.AddSingleton<IAgentDefinition, OrchestratorAgentDefinition>();
        services.AddSingleton<IAgentDefinition, AuthAgentDefinition>();
        services.AddSingleton<IAgentDefinition, SpecializedAgentDefinition>();

        // Build registry from all definitions
        services.AddSingleton(sp =>
        {
            var registry = new AgentRegistry();
            var options = sp.GetRequiredService<IOptions<LlmOptions>>().Value;
            var definitions = sp.GetServices<IAgentDefinition>();

            foreach (var def in definitions)
            {
                var chatClient = CreateChatClient(options);
                var tools = def.GetTools(sp);
                var agent = new ChatClientAgent(
                    chatClient,
                    instructions: def.SystemPrompt,
                    name: def.Id,
                    description: def.Description,
                    tools: tools.ToList());
                registry.Register(def, agent);
            }

            return registry;
        });

        // Register workflow factory (uses registry for handoff workflow)
        services.AddSingleton<MultiAgentWorkflowFactory>();

        // Replace the default orchestrator with multi-agent orchestrator
        services.AddScoped<IOrchestrator, MultiAgentOrchestrator>();

        return services;
    }

    private static IChatClient CreateChatClient(LlmOptions options)
    {
        return options.Provider switch
        {
            "AzureOpenAI" when options.AzureOpenAI is { Endpoint: not null, ApiKey: not null } =>
                CreateAzureOpenAIChatClient(options.AzureOpenAI),

            "OpenAI" when options.OpenAI is { ApiKey: not null } =>
                CreateOpenAIChatClient(options.OpenAI),

            "HuggingFace" when options.HuggingFace is { ApiKey: not null } =>
                CreateHuggingFaceChatClient(options.HuggingFace),

            _ => throw new InvalidOperationException($"Invalid provider configuration: {options.Provider}")
        };
    }

    private static IChatClient CreateAzureOpenAIChatClient(AzureOpenAIOptions options)
    {
        var client = new Azure.AI.OpenAI.AzureOpenAIClient(
            new Uri(options.Endpoint!),
            new System.ClientModel.ApiKeyCredential(options.ApiKey!));
        return client.GetChatClient(options.DeploymentName).AsIChatClient();
    }

    private static IChatClient CreateOpenAIChatClient(OpenAIOptions options)
    {
        OpenAI.OpenAIClient client;
        if (!string.IsNullOrEmpty(options.Endpoint))
        {
            var clientOptions = new OpenAI.OpenAIClientOptions
            {
                Endpoint = new Uri(options.Endpoint)
            };
            client = new OpenAI.OpenAIClient(
                new System.ClientModel.ApiKeyCredential(options.ApiKey!),
                clientOptions);
        }
        else
        {
            client = new OpenAI.OpenAIClient(options.ApiKey!);
        }

        return client.GetChatClient(options.Model).AsIChatClient();
    }

    private static IChatClient CreateHuggingFaceChatClient(HuggingFaceOptions options)
    {
        var endpointStr = !string.IsNullOrEmpty(options.Endpoint)
            ? options.Endpoint
            : "https://api-inference.huggingface.co/v1/";

        if (!endpointStr.EndsWith("/v1/") && !endpointStr.EndsWith("/v1"))
        {
            endpointStr = endpointStr.TrimEnd('/') + "/v1/";
        }

        var clientOptions = new OpenAI.OpenAIClientOptions
        {
            Endpoint = new Uri(endpointStr)
        };

        var client = new OpenAI.OpenAIClient(
            new System.ClientModel.ApiKeyCredential(options.ApiKey!),
            clientOptions);

        return client.GetChatClient(options.Model).AsIChatClient();
    }
}
