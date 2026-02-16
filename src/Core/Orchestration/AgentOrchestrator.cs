using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.Agents.AI;
using Microsoft.Extensions.Logging;
using DummyAgent.Core.AgentFramework;
using DummyAgent.Core.Authentication;
using DummyAgent.Domain.Models;

namespace DummyAgent.Core.Orchestration;

public class AgentOrchestrator(
    AIAgent agent,
    ThreadManager threadManager,
    IntentResolver intentResolver,
    InMemoryConversationStore conversationMemory,
    PiiFilter piiFilter,
    HandoffService handoffService,
    AgentOptionsFactory agentOptionsFactory,
    IAuthenticationService authService,
    ILogger<AgentOrchestrator> logger) : IOrchestrator
{
    private record AgentJsonResponse(
        string Response,
        List<string>? Suggestions);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public const string SystemPrompt = """
        You are a helpful utility billing support assistant. Be friendly but professional.
        Only greet on the first message of a conversation.

        Always respond with JSON:
        {"response": "...", "suggestions": ["...", "..."]}

        TOOLS: When you call a tool, ALWAYS include the results in your response. Never say "let me check" without providing the actual data.

        SUGGESTIONS: 2-3 short prompts the user could send next (e.g., "Show my payment history", "Set up AutoPay").
        """;

    public async Task<CanonicalResponse> ProcessAsync(CanonicalMessage message)
    {
        var context = conversationMemory.GetOrCreate(message.SessionId);
        var maskedInput = piiFilter.Mask(message.Text);

        // GUARDRAIL: Check intent before invoking AIAgent
        var intentResult = intentResolver.Resolve(maskedInput);

        VerifiedQuestion? question = null;
        string agentInput;

        if (!intentResult.IsMatch || intentResult.MatchedQuestion is null)
        {
            logger.LogInformation("No intent matched for input: {Input}", maskedInput);

            // CustomerMemory (AIContextProvider) automatically injects auth context
            agentInput = $"""
                [SYSTEM NOTE: This question did not match our verified question set.
                Provide a friendly professional response.]

                Customer question: {maskedInput}
                """;
        }
        else
        {
            question = intentResult.MatchedQuestion;
            logger.LogInformation("Matched intent: {QuestionId}, proceeding with AIAgent", question.Id);
            agentInput = maskedInput;
        }

        // Get existing session or create new one from agent
        var session = threadManager.Get(message.SessionId);
        if (session is null)
        {
            session = await agent.CreateSessionAsync();
            threadManager.Store(message.SessionId, session);
            logger.LogDebug("Session {SessionId}: Created new conversation session", message.SessionId);
        }

        // Handle authentication if required (may update context with RequiredAuthLevel)
        var authResult = await HandleAuthenticationAsync(
            message, context, question, maskedInput);

        if (authResult is not null)
        {
            return authResult;
        }

        // Refresh context and sync to CustomerMemory before running agent
        context = conversationMemory.GetOrCreate(message.SessionId);
        SyncContextToMemory(session, context);

        try
        {
            logger.LogDebug("Session {SessionId}: Sending prompt to agent:\n{AgentInput}", message.SessionId, agentInput);

            var options = agentOptionsFactory.CreateOptions(question);
            var result = await agent.RunAsync(agentInput, session, options);
            var maskedResponse = piiFilter.Mask(result.Text ?? "");

            logger.LogDebug("Session {SessionId}: Agent raw response:\n{Response}", message.SessionId, maskedResponse);

            // CustomerMemory (AIContextProvider) automatically extracts credentials via InvokedAsync
            var (responseText, suggestions) = ParseJsonResponse(maskedResponse);

            logger.LogDebug("Session {SessionId}: Parsed response - Text length: {Length}, Suggestions: {Suggestions}",
                message.SessionId, responseText.Length, string.Join(", ", suggestions));

            return new CanonicalResponse(
                Text: responseText,
                Suggestions: suggestions
            );
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Agent execution failed");
            return await handoffService.CreateHandoffAsync(
                message.SessionId,
                maskedInput,
                context,
                session,
                EscalationReason.PluginFailure,
                ex.Message);
        }
    }

    public async IAsyncEnumerable<StreamingUpdate> ProcessStreamingAsync(
        CanonicalMessage message,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var context = conversationMemory.GetOrCreate(message.SessionId);
        var maskedInput = piiFilter.Mask(message.Text);

        // GUARDRAIL: Check intent before invoking AIAgent
        var intentResult = intentResolver.Resolve(maskedInput);

        VerifiedQuestion? question = null;
        string agentInput;

        if (!intentResult.IsMatch || intentResult.MatchedQuestion is null)
        {
            logger.LogInformation("No intent matched for input: {Input}", maskedInput);
            agentInput = $"""
                [SYSTEM NOTE: This question did not match our verified question set.
                Provide a friendly professional response.]

                Customer question: {maskedInput}
                """;
        }
        else
        {
            question = intentResult.MatchedQuestion;
            logger.LogInformation("Matched intent: {QuestionId}, proceeding with AIAgent streaming", question.Id);
            agentInput = maskedInput;
        }

        // Get existing session or create new one from agent
        var session = threadManager.Get(message.SessionId);
        if (session is null)
        {
            session = await agent.CreateSessionAsync(cancellationToken);
            threadManager.Store(message.SessionId, session);
            logger.LogDebug("Session {SessionId}: Created new conversation session (streaming)", message.SessionId);
        }

        // Handle authentication if required (may update context with RequiredAuthLevel)
        var authResult = await HandleAuthenticationAsync(
            message, context, question, maskedInput);

        if (authResult is not null)
        {
            logger.LogDebug("Session {SessionId}: Returning auth failure (streaming)", message.SessionId);
            yield return new StreamingUpdate(Text: authResult.Text);
            yield return new StreamingUpdate(IsDone: true, Suggestions: authResult.Suggestions);
            yield break;
        }

        // Refresh context and sync to CustomerMemory before running agent
        context = conversationMemory.GetOrCreate(message.SessionId);
        SyncContextToMemory(session, context);

        logger.LogDebug("Session {SessionId}: Sending prompt to agent (streaming):\n{AgentInput}", message.SessionId, agentInput);

        var options = agentOptionsFactory.CreateOptions(question);
        var fullJson = new System.Text.StringBuilder();
        var streamParser = new JsonResponseStreamParser();

        // Stream JSON response, extracting "response" field content in real-time
        await foreach (var update in agent.RunStreamingAsync(agentInput, session, options, cancellationToken))
        {
            if (update.Text is not null)
            {
                fullJson.Append(update.Text);

                // Extract any new response text and stream it
                var extractedText = streamParser.ProcessChunk(update.Text);
                if (!string.IsNullOrEmpty(extractedText))
                {
                    var maskedChunk = piiFilter.Mask(extractedText);
                    yield return new StreamingUpdate(Text: maskedChunk);
                }
            }
        }

        logger.LogDebug("Session {SessionId}: Agent raw response (streaming):\n{Response}", message.SessionId, fullJson.ToString());

        // CustomerMemory (AIContextProvider) automatically extracts credentials via InvokedAsync
        var (_, suggestions) = ParseJsonResponse(fullJson.ToString());

        yield return new StreamingUpdate(IsDone: true, Suggestions: suggestions);
    }

    /// <summary>
    /// Handles authentication flow for protected questions.
    /// Returns a response if auth is needed/failed, null if auth is satisfied.
    /// </summary>
    private async Task<CanonicalResponse?> HandleAuthenticationAsync(
        CanonicalMessage message,
        ConversationContext context,
        VerifiedQuestion? question,
        string maskedInput)
    {
        // No auth required for this question
        if (question is null || question.RequiredAuthLevel == AuthenticationLevel.None)
        {
            return null;
        }

        var requiredLevel = question.RequiredAuthLevel;

        // Already authenticated at required level
        if (context.AuthLevel >= requiredLevel)
        {
            logger.LogInformation(
                "Session {SessionId} already authenticated at {Level}",
                message.SessionId, context.AuthLevel);
            return null;
        }

        // Try to parse credentials from user input (regex-based)
        var verificationRequest = authService.ParseVerificationInput(
            maskedInput, message.SessionId, message.Channel);

        // If regex didn't find credentials, try pending credentials from context
        if (verificationRequest is null && context.PendingCredentials?.HasAny == true)
        {
            var pending = context.PendingCredentials;
            verificationRequest = new VerificationRequest(
                SessionId: message.SessionId,
                Channel: message.Channel,
                AccountNumber: pending.AccountNumber,
                Last4SSN: pending.Last4Ssn,
                ZipCode: pending.ZipCode,
                Pin: pending.Pin);

            logger.LogInformation(
                "Using pending credentials from context for session {SessionId}",
                message.SessionId);
        }

        if (verificationRequest is not null)
        {
            logger.LogInformation(
                "Credentials detected, attempting verification for session {SessionId}",
                message.SessionId);

            // If user is already at Basic and we need Elevated, pass their account number
            if (context.AuthLevel == AuthenticationLevel.Basic &&
                requiredLevel == AuthenticationLevel.Elevated &&
                context.AccountId is not null)
            {
                verificationRequest = verificationRequest with { AccountNumber = context.AccountId };
            }

            var result = await authService.VerifyAsync(verificationRequest);

            if (result.Success && result.GrantedLevel >= requiredLevel)
            {
                // Update context with new auth state (clears pending credentials)
                var updatedContext = context.WithAuthentication(
                    result.GrantedLevel,
                    result.AccountId!,
                    result.CustomerName!,
                    GetAuthMethod(verificationRequest));

                conversationMemory.Update(message.SessionId, updatedContext);

                logger.LogInformation(
                    "Session {SessionId} verified at level {Level} for customer {Customer}",
                    message.SessionId, result.GrantedLevel, result.CustomerName);

                // Return null to proceed with the original request
                return null;
            }

            // Verification failed
            logger.LogWarning(
                "Verification failed for session {SessionId}: {Reason}",
                message.SessionId, result.FailureReason);

            return new CanonicalResponse(
                Text: result.FailureReason ?? "Verification failed. Please try again.",
                Suggestions: ["Try again", "Speak with a representative"]
            );
        }

        // No credentials provided - set required auth level and let agent ask naturally
        logger.LogInformation(
            "Session {SessionId} requires auth level {Level}, letting agent ask for credentials",
            message.SessionId, requiredLevel);

        var contextWithAuthRequired = context with
        {
            RequiredAuthLevel = requiredLevel,
            AwaitingCredentials = true
        };
        conversationMemory.Update(message.SessionId, contextWithAuthRequired);

        // Return null to let agent proceed - CustomerMemory will inject auth requirements
        return null;
    }

    private static string GetAuthMethod(VerificationRequest request)
    {
        if (!string.IsNullOrEmpty(request.Pin))
            return "PIN";
        if (!string.IsNullOrEmpty(request.Last4SSN))
            return "KBV-SSN";
        if (!string.IsNullOrEmpty(request.ZipCode))
            return "KBV-ZIP";
        return "Unknown";
    }

    /// <summary>
    /// Syncs the conversation context to the session's CustomerMemory before agent runs.
    /// </summary>
    private static void SyncContextToMemory(AgentSession session, ConversationContext context)
    {
        if (session is ChatClientAgentSession chatSession &&
            chatSession.AIContextProvider is CustomerMemory memory)
        {
            memory.UpdateContext(context);
        }
    }

    internal static (string text, List<string> suggestions) ParseJsonResponse(string response)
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
            // Fallback: treat as plain text (shouldn't happen with JSON mode)
        }

        return (response, []);
    }
}
