using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using DummyAgent.Core.Authentication;
using DummyAgent.Core.MultiAgent.Agents;
using DummyAgent.Core.Orchestration;
using DummyAgent.Domain.Models;

namespace DummyAgent.Core.MultiAgent;

/// <summary>
/// Multi-agent orchestrator using Microsoft Agent Framework handoff workflows.
/// Coordinates between Orchestrator, Auth, and Specialized agents via automatic handoff routing.
/// </summary>
public class MultiAgentOrchestrator(
    MultiAgentWorkflowFactory workflowFactory,
    InMemoryConversationStore conversationStore,
    ChatHistoryStore chatHistoryStore,
    VerifyCredentialsTool verifyCredentialsTool,
    PiiFilter piiFilter,
    ILogger<MultiAgentOrchestrator> logger) : IOrchestrator
{
    private record AgentJsonResponse(
        string Response,
        List<string>? Suggestions);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public async Task<CanonicalResponse> ProcessAsync(CanonicalMessage message)
    {
        logger.LogDebug("[MultiAgentOrchestrator] Processing message for session {SessionId}", message.SessionId);

        // Set the session ID on the verify tool so it can update the store on success
        verifyCredentialsTool.CurrentSessionId = message.SessionId;

        // Get current state and determine starting agent
        var context = conversationStore.GetOrCreate(message.SessionId);
        var startAgentId = ResolveInitialAgent(context);

        logger.LogDebug("[MultiAgentOrchestrator] Starting with agent: {AgentId}", startAgentId);

        // Create handoff workflow starting with the resolved agent
        var workflow = workflowFactory.CreateHandoffWorkflow(startAgentId);

        // Build input messages with state context and conversation history
        var stateContext = BuildStateContext(context);
        var history = chatHistoryStore.GetHistory(message.SessionId);

        logger.LogDebug("[MultiAgentOrchestrator] Session {SessionId} history: {HistoryCount} messages", message.SessionId, history.Count);
        foreach (var msg in history)
        {
            logger.LogDebug("[MultiAgentOrchestrator]   {Role}: {Text}", msg.Role, msg.Text?.Length > 200 ? msg.Text[..200] + "..." : msg.Text);
        }

        var inputMessages = new List<ChatMessage> { new(ChatRole.System, stateContext) };
        inputMessages.AddRange(history);
        inputMessages.Add(new ChatMessage(ChatRole.User, message.Text));

        try
        {
            // Execute the handoff workflow
            await using var run = await InProcessExecution.StreamAsync(workflow, inputMessages);
            await run.TrySendMessageAsync(new TurnToken(emitEvents: true));

            string? responseText = null;
            string? lastAgentId = null;
            string? lastExecutorAgentId = null; // Track which agent executor handled the turn

            await foreach (var evt in run.WatchStreamAsync())
            {
                // Log all events for debugging
                // logger.LogDebug("[MultiAgentOrchestrator] Event: {EventType}, Data: {DataType}",
                //     evt.GetType().Name,
                //     evt switch
                //     {
                //         AgentResponseUpdateEvent e => $"ExecutorId={e.ExecutorId}, Data={e.Data?.GetType().Name}",
                //         WorkflowOutputEvent o => $"Data={o.Data?.GetType().Name}",
                //         _ => evt.ToString()
                //     });

                switch (evt)
                {
                    case ExecutorInvokedEvent invokedEvt:
                        // Track which agent executor is handling the turn (skip HandoffStart/HandoffEnd)
                        var executorId = invokedEvt.ExecutorId;
                        if (!executorId.StartsWith("Handoff"))
                        {
                            // Extract agent name from executor ID (e.g., "orchestrator_abc123" -> "orchestrator")
                            lastExecutorAgentId = ExtractAgentName(executorId);
                            logger.LogDebug("[MultiAgentOrchestrator] Agent handling turn: {AgentId}", lastExecutorAgentId);
                        }
                        break;

                    case AgentResponseUpdateEvent updateEvt when updateEvt.Data is string chunk:
                        // Accumulate streaming response
                        responseText = (responseText ?? "") + chunk;
                        lastAgentId = updateEvt.ExecutorId;
                        logger.LogDebug("[MultiAgentOrchestrator] Chunk from {AgentId}: {Chunk}",
                            updateEvt.ExecutorId, chunk.Length > 100 ? chunk[..100] + "..." : chunk);
                        break;

                    case WorkflowOutputEvent outputEvt when outputEvt.Data is List<ChatMessage> outputMessages:
                        // Get the final assistant message
                        var lastAssistant = outputMessages.LastOrDefault(m => m.Role == ChatRole.Assistant);
                        if (lastAssistant?.Text is not null)
                        {
                            responseText = lastAssistant.Text;
                        }
                        logger.LogDebug("[MultiAgentOrchestrator] WorkflowOutput: {MessageCount} messages",
                            outputMessages.Count);
                        break;
                }
            }

            // Persist the last active agent for session continuity
            if (lastExecutorAgentId is not null)
            {
                var updatedContext = context with { LastActiveAgentId = lastExecutorAgentId };
                conversationStore.Update(message.SessionId, updatedContext);
                logger.LogDebug("[MultiAgentOrchestrator] Persisted last active agent: {AgentId}", lastExecutorAgentId);
            }

            // Persist conversation history for multi-turn continuity (raw text so agents can use credentials)
            chatHistoryStore.Append(message.SessionId, new ChatMessage(ChatRole.User, message.Text));
            if (responseText is not null)
            {
                chatHistoryStore.Append(message.SessionId, new ChatMessage(ChatRole.Assistant, responseText));
            }

            if (responseText is null)
            {
                logger.LogWarning("[MultiAgentOrchestrator] No response from workflow");
                return new CanonicalResponse(
                    Text: "I'm sorry, I wasn't able to process your request. Please try again.",
                    Suggestions: []);
            }

            logger.LogDebug("[MultiAgentOrchestrator] Final response from agent {AgentId}: {ResponseLength} chars",
                lastExecutorAgentId ?? "unknown", responseText.Length);

            var maskedResponse = piiFilter.Mask(responseText);
            var (text, suggestions) = ParseJsonResponse(maskedResponse);

            return new CanonicalResponse(Text: text, Suggestions: suggestions, AgentId: lastExecutorAgentId);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "[MultiAgentOrchestrator] Workflow execution failed");
            return new CanonicalResponse(
                Text: "I'm having trouble processing your request. Please try again or speak with a representative.",
                Suggestions: []);
        }
    }

    public async IAsyncEnumerable<StreamingUpdate> ProcessStreamingAsync(
        CanonicalMessage message,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        logger.LogDebug("[MultiAgentOrchestrator] Processing streaming message for session {SessionId}", message.SessionId);

        // Set the session ID on the verify tool
        verifyCredentialsTool.CurrentSessionId = message.SessionId;

        // Get current state and determine starting agent
        var context = conversationStore.GetOrCreate(message.SessionId);
        var startAgentId = ResolveInitialAgent(context);

        logger.LogDebug("[MultiAgentOrchestrator] Starting with agent: {AgentId}", startAgentId);

        // Create handoff workflow
        var workflow = workflowFactory.CreateHandoffWorkflow(startAgentId);

        // Build input messages with state context and conversation history
        var stateContext = BuildStateContext(context);
        var history = chatHistoryStore.GetHistory(message.SessionId);

        logger.LogDebug("[MultiAgentOrchestrator] Session {SessionId} history: {HistoryCount} messages", message.SessionId, history.Count);
        foreach (var msg in history)
        {
            logger.LogDebug("[MultiAgentOrchestrator]   {Role}: {Text}", msg.Role, msg.Text?.Length > 200 ? msg.Text[..200] + "..." : msg.Text);
        }

        var inputMessages = new List<ChatMessage> { new(ChatRole.System, stateContext) };
        inputMessages.AddRange(history);
        inputMessages.Add(new ChatMessage(ChatRole.User, message.Text));

        StreamingRun? run = null;
        try
        {
            run = await InProcessExecution.StreamAsync(workflow, inputMessages, null, cancellationToken);
            await run.TrySendMessageAsync(new TurnToken(emitEvents: true));

            var fullResponse = new StringBuilder();
            var streamParser = new JsonResponseStreamParser();
            string? lastExecutorAgentId = null;
            string? lastEmittedAgentId = null;

            await foreach (var evt in run.WatchStreamAsync().WithCancellation(cancellationToken))
            {
                switch (evt)
                {
                    case ExecutorInvokedEvent invokedEvt:
                        // Track which agent executor is handling the turn (skip HandoffStart/HandoffEnd)
                        var strmExecutorId = invokedEvt.ExecutorId;
                        if (!strmExecutorId.StartsWith("Handoff"))
                        {
                            lastExecutorAgentId = ExtractAgentName(strmExecutorId);
                        }
                        break;

                    case AgentResponseUpdateEvent updateEvt when updateEvt.Data is string chunk:
                        fullResponse.Append(chunk);

                        // Extract response text and stream it
                        var extractedText = streamParser.ProcessChunk(chunk);
                        if (!string.IsNullOrEmpty(extractedText))
                        {
                            var maskedChunk = piiFilter.Mask(extractedText);
                            // Emit AgentId when it's new or changed
                            string? agentIdToEmit = null;
                            if (lastExecutorAgentId != lastEmittedAgentId)
                            {
                                agentIdToEmit = lastExecutorAgentId;
                                lastEmittedAgentId = lastExecutorAgentId;
                            }
                            yield return new StreamingUpdate(Text: maskedChunk, AgentId: agentIdToEmit);
                        }
                        break;

                    case WorkflowOutputEvent:
                        // Workflow complete
                        break;
                }
            }

            // Persist the last active agent for session continuity
            if (lastExecutorAgentId is not null)
            {
                var updatedContext = context with { LastActiveAgentId = lastExecutorAgentId };
                conversationStore.Update(message.SessionId, updatedContext);
            }

            // Persist conversation history for multi-turn continuity (raw text so agents can use credentials)
            chatHistoryStore.Append(message.SessionId, new ChatMessage(ChatRole.User, message.Text));
            var fullResponseText = fullResponse.ToString();
            if (!string.IsNullOrEmpty(fullResponseText))
            {
                chatHistoryStore.Append(message.SessionId, new ChatMessage(ChatRole.Assistant, fullResponseText));
            }

            var (_, suggestions) = ParseJsonResponse(fullResponseText);
            yield return new StreamingUpdate(IsDone: true, Suggestions: suggestions);
        }
        finally
        {
            if (run is not null)
            {
                await run.DisposeAsync();
            }
        }
    }

    /// <summary>
    /// Resolves which agent should handle the initial message based on session state.
    /// </summary>
    private string ResolveInitialAgent(ConversationContext context)
    {
        // Priority 1: If user is authenticated, route to specialized agent
        if (context.AuthLevel > AuthenticationLevel.None)
        {
            logger.LogDebug("[ResolveInitialAgent] User authenticated at {Level}, routing to specialized_agent",
                context.AuthLevel);
            return SpecializedAgentDefinition.AgentId;
        }

        // Priority 2: If awaiting credentials, continue with auth agent
        if (context.AwaitingCredentials)
        {
            logger.LogDebug("[ResolveInitialAgent] Awaiting credentials, routing to auth_agent");
            return AuthAgentDefinition.AgentId;
        }

        // Priority 3: Resume with last active agent if it was auth_agent (continuing auth flow)
        if (context.LastActiveAgentId == AuthAgentDefinition.AgentId)
        {
            logger.LogDebug("[ResolveInitialAgent] Resuming with last active agent: {AgentId}",
                context.LastActiveAgentId);
            return AuthAgentDefinition.AgentId;
        }

        // Default: Start with orchestrator
        logger.LogDebug("[ResolveInitialAgent] Default routing to orchestrator");
        return OrchestratorAgentDefinition.AgentId;
    }

    /// <summary>
    /// Extracts the agent name from an executor ID (e.g., "orchestrator_abc123" -> "orchestrator").
    /// </summary>
    private static string ExtractAgentName(string executorId)
    {
        // Executor IDs are formatted as "{agentName}_{guid}"
        // Handle special cases like "auth_agent" which has underscore in the name
        if (executorId.StartsWith("auth_agent"))
            return AuthAgentDefinition.AgentId;
        if (executorId.StartsWith("specialized_agent"))
            return SpecializedAgentDefinition.AgentId;
        if (executorId.StartsWith("orchestrator"))
            return OrchestratorAgentDefinition.AgentId;

        // Fallback: take everything before the last underscore+guid pattern
        var lastUnderscore = executorId.LastIndexOf('_');
        return lastUnderscore > 0 ? executorId[..lastUnderscore] : executorId;
    }

    /// <summary>
    /// Builds a state context string to inject into the conversation.
    /// </summary>
    private static string BuildStateContext(ConversationContext context)
    {
        var sb = new StringBuilder();
        sb.AppendLine("[CURRENT STATE]");
        sb.AppendLine($"AuthLevel: {context.AuthLevel}");

        if (context.VerifiedCustomerName is not null)
            sb.AppendLine($"CustomerName: {context.VerifiedCustomerName}");

        if (context.AccountId is not null)
            sb.AppendLine($"AccountId: {context.AccountId}");

        if (context.AwaitingCredentials)
            sb.AppendLine("AwaitingCredentials: true");

        if (context.RequiredAuthLevel > AuthenticationLevel.None)
            sb.AppendLine($"RequiredAuthLevel: {context.RequiredAuthLevel}");

        return sb.ToString();
    }

    private static (string text, List<string> suggestions) ParseJsonResponse(string response)
    {
        try
        {
            var parsed = JsonSerializer.Deserialize<AgentJsonResponse>(response, JsonOptions);

            if (parsed?.Response is not null)
            {
                var suggestions = parsed.Suggestions?.Take(3).ToList() ?? [];
                return (parsed.Response, suggestions);
            }
        }
        catch (JsonException)
        {
            // Fallback: treat as plain text
        }

        return (response, []);
    }
}
