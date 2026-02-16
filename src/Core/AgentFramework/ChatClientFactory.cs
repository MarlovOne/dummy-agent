using System.ClientModel;
using Azure.AI.OpenAI;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using OpenAI;

namespace DummyAgent.Core.AgentFramework;

public static class ChatClientFactory
{
    /// <summary>
    /// Creates an AIAgent without context provider support (backward compatible).
    /// </summary>
    public static AIAgent CreateAgent(
        LlmOptions options,
        string instructions,
        IEnumerable<AITool> tools,
        LoggingMiddleware? loggingMiddleware = null)
    {
        var (agent, _) = CreateAgentWithClient(options, instructions, tools, loggingMiddleware);
        return agent;
    }

    /// <summary>
    /// Creates an AIAgent with IChatClient exposed for context providers.
    /// </summary>
    public static (AIAgent Agent, IChatClient ChatClient) CreateAgentWithClient(
        LlmOptions options,
        string instructions,
        IEnumerable<AITool> tools,
        LoggingMiddleware? loggingMiddleware = null,
        Func<ChatClientAgentOptions.AIContextProviderFactoryContext, CancellationToken, ValueTask<AIContextProvider>>? contextProviderFactory = null)
    {
        var (baseAgent, chatClient) = options.Provider switch
        {
            "AzureOpenAI" when options.AzureOpenAI is { Endpoint: not null, ApiKey: not null } =>
                CreateAzureOpenAIAgentWithClient(options.AzureOpenAI, instructions, tools, contextProviderFactory),

            "OpenAI" when options.OpenAI is { ApiKey: not null } =>
                CreateOpenAIAgentWithClient(options.OpenAI, instructions, tools, contextProviderFactory),

            "HuggingFace" when options.HuggingFace is { ApiKey: not null } =>
                CreateHuggingFaceAgentWithClient(options.HuggingFace, instructions, tools, contextProviderFactory),

            _ => throw new InvalidOperationException(
                $"Invalid provider configuration: {options.Provider}. " +
                "Ensure the provider is configured with required credentials.")
        };

        if (loggingMiddleware is null)
            return (baseAgent, chatClient);

        var agentWithMiddleware = baseAgent
            .AsBuilder()
            .Use(runFunc: loggingMiddleware.AgentRunMiddleware, runStreamingFunc: loggingMiddleware.AgentRunStreamingMiddleware)
            .Use(loggingMiddleware.FunctionCallMiddleware)
            .Build();

        return (agentWithMiddleware, chatClient);
    }

    private static (AIAgent Agent, IChatClient ChatClient) CreateAzureOpenAIAgentWithClient(
        AzureOpenAIOptions options,
        string instructions,
        IEnumerable<AITool> tools,
        Func<ChatClientAgentOptions.AIContextProviderFactoryContext, CancellationToken, ValueTask<AIContextProvider>>? contextProviderFactory)
    {
        var client = new AzureOpenAIClient(
            new Uri(options.Endpoint!),
            new ApiKeyCredential(options.ApiKey!));

        var chatClient = client.GetChatClient(options.DeploymentName).AsIChatClient();
        var agentOptions = new ChatClientAgentOptions
        {
            ChatOptions = new ChatOptions
            {
                Instructions = instructions,
                Tools = tools.ToList()
            },
            AIContextProviderFactory = contextProviderFactory
        };

        return (chatClient.AsAIAgent(agentOptions), chatClient);
    }

    private static (AIAgent Agent, IChatClient ChatClient) CreateOpenAIAgentWithClient(
        OpenAIOptions options,
        string instructions,
        IEnumerable<AITool> tools,
        Func<ChatClientAgentOptions.AIContextProviderFactoryContext, CancellationToken, ValueTask<AIContextProvider>>? contextProviderFactory)
    {
        var client = CreateOpenAIClient(options);
        var chatClient = client.GetChatClient(options.Model).AsIChatClient();
        var agentOptions = new ChatClientAgentOptions
        {
            ChatOptions = new ChatOptions
            {
                Instructions = instructions,
                Tools = tools.ToList()
            },
            AIContextProviderFactory = contextProviderFactory
        };

        return (chatClient.AsAIAgent(agentOptions), chatClient);
    }

    private static OpenAIClient CreateOpenAIClient(OpenAIOptions options)
    {
        if (!string.IsNullOrEmpty(options.Endpoint))
        {
            var clientOptions = new OpenAIClientOptions
            {
                Endpoint = new Uri(options.Endpoint)
            };
            return new OpenAIClient(new ApiKeyCredential(options.ApiKey!), clientOptions);
        }

        return new OpenAIClient(options.ApiKey!);
    }

    private static (AIAgent Agent, IChatClient ChatClient) CreateHuggingFaceAgentWithClient(
        HuggingFaceOptions options,
        string instructions,
        IEnumerable<AITool> tools,
        Func<ChatClientAgentOptions.AIContextProviderFactoryContext, CancellationToken, ValueTask<AIContextProvider>>? contextProviderFactory)
    {
        // HuggingFace Inference API is OpenAI-compatible
        var endpointStr = !string.IsNullOrEmpty(options.Endpoint)
            ? options.Endpoint
            : "https://api-inference.huggingface.co/v1/";

        if (!endpointStr.EndsWith("/v1/") && !endpointStr.EndsWith("/v1"))
        {
            endpointStr = endpointStr.TrimEnd('/') + "/v1/";
        }

        var clientOptions = new OpenAIClientOptions
        {
            Endpoint = new Uri(endpointStr)
        };

        var client = new OpenAIClient(
            new ApiKeyCredential(options.ApiKey!),
            clientOptions);

        var chatClient = client.GetChatClient(options.Model).AsIChatClient();
        var agentOptions = new ChatClientAgentOptions
        {
            ChatOptions = new ChatOptions
            {
                Instructions = instructions,
                Tools = tools.ToList()
            },
            AIContextProviderFactory = contextProviderFactory
        };

        return (chatClient.AsAIAgent(agentOptions), chatClient);
    }
}
