using System.Text.Json;
using Microsoft.Agents.AI;
using Microsoft.Extensions.Logging;
using DummyAgent.Domain.Models;

namespace DummyAgent.Core.Orchestration;

public class HandoffService(ILogger<HandoffService> logger)
{
    private static readonly Dictionary<EscalationReason, string> EscalationMessages = new()
    {
        [EscalationReason.NoIntentMatch] =
            "I'm not quite sure how to help with that specific question. " +
            "Let me connect you with a customer service representative who can assist you better.",

        [EscalationReason.PluginFailure] =
            "I'm having trouble accessing the information you need right now. " +
            "Let me transfer you to a representative who can help.",

        [EscalationReason.AuthenticationRequired] =
            "To help with this request, I'll need to verify your identity. " +
            "A customer service representative can assist you with that.",

        [EscalationReason.CustomerRequest] =
            "Of course! I'll connect you with a customer service representative right away.",

        [EscalationReason.SentimentDetected] =
            "I understand this situation may be frustrating. " +
            "Let me connect you with a representative who can provide more personalized assistance."
    };

    public async Task<CanonicalResponse> CreateHandoffAsync(
        string sessionId,
        string userInput,
        ConversationContext context,
        AgentSession? thread,
        EscalationReason reason,
        string? additionalInfo = null)
    {
        var packet = await BuildHandoffPacketAsync(sessionId, userInput, context, thread, reason, additionalInfo);

        LogHandoff(packet);

        var message = EscalationMessages.GetValueOrDefault(
            reason,
            EscalationMessages[EscalationReason.NoIntentMatch]);

        return new CanonicalResponse(
            Text: message,
            Suggestions: ["Start over", "Contact us by phone"]
        );
    }

    private static async Task<HandoffPacket> BuildHandoffPacketAsync(
        string sessionId,
        string userInput,
        ConversationContext context,
        AgentSession? thread,
        EscalationReason reason,
        string? additionalInfo)
    {
        var conversationSummary = await BuildConversationSummaryAsync(thread);

        return new HandoffPacket(
            ConversationId: sessionId,
            CustomerId: null, // Would come from auth context
            AccountNumber: context.AccountId,
            Intent: userInput,
            Sentiment: null, // Could be enhanced with sentiment analysis
            MatchedQuestion: null,
            CustomerContext: conversationSummary,
            EscalationReason: FormatReason(reason, additionalInfo)
        );
    }

    private static Task<string> BuildConversationSummaryAsync(AgentSession? thread)
    {
        if (thread is null)
            return Task.FromResult("No prior conversation");

        try
        {
            var serialized = JsonSerializer.SerializeToElement(thread);
            var messages = ExtractMessagesFromThread(serialized);

            if (messages.Count == 0)
                return Task.FromResult("No prior conversation");

            return Task.FromResult(string.Join("\n---\n", messages.TakeLast(10)));
        }
        catch
        {
            return Task.FromResult("Unable to retrieve conversation history");
        }
    }

    private static List<string> ExtractMessagesFromThread(JsonElement serialized)
    {
        var messages = new List<string>();

        // Navigate to chatHistoryProviderState.messages in the serialized session
        if (serialized.TryGetProperty("chatHistoryProviderState", out var storeState) &&
            storeState.TryGetProperty("messages", out var messagesArray) &&
            messagesArray.ValueKind == JsonValueKind.Array)
        {
            foreach (var msg in messagesArray.EnumerateArray())
            {
                var role = msg.TryGetProperty("role", out var roleProp)
                    ? roleProp.GetString() ?? "unknown"
                    : "unknown";

                var displayRole = role.Equals("user", StringComparison.OrdinalIgnoreCase)
                    ? "Customer"
                    : "Agent";

                // Skip system messages
                if (role.Equals("system", StringComparison.OrdinalIgnoreCase))
                    continue;

                // Get content from "contents" array (Agent Framework format)
                var content = "";
                if (msg.TryGetProperty("contents", out var contentsProp) &&
                    contentsProp.ValueKind == JsonValueKind.Array)
                {
                    var parts = new List<string>();
                    foreach (var part in contentsProp.EnumerateArray())
                    {
                        if (part.TryGetProperty("text", out var textProp))
                        {
                            parts.Add(textProp.GetString() ?? "");
                        }
                    }
                    content = string.Join(" ", parts);
                }
                // Fallback: try "content" field (alternate format)
                else if (msg.TryGetProperty("content", out var contentProp))
                {
                    if (contentProp.ValueKind == JsonValueKind.String)
                    {
                        content = contentProp.GetString() ?? "";
                    }
                    else if (contentProp.ValueKind == JsonValueKind.Array)
                    {
                        var parts = new List<string>();
                        foreach (var part in contentProp.EnumerateArray())
                        {
                            if (part.TryGetProperty("text", out var textProp))
                            {
                                parts.Add(textProp.GetString() ?? "");
                            }
                        }
                        content = string.Join(" ", parts);
                    }
                }

                if (!string.IsNullOrWhiteSpace(content))
                {
                    messages.Add($"{displayRole}: {content}");
                }
            }
        }

        return messages;
    }

    private static string FormatReason(EscalationReason reason, string? additionalInfo)
    {
        var baseReason = reason switch
        {
            EscalationReason.NoIntentMatch => "No matching intent found",
            EscalationReason.PluginFailure => "Data retrieval failure",
            EscalationReason.AuthenticationRequired => "Authentication required",
            EscalationReason.CustomerRequest => "Customer requested representative",
            EscalationReason.SentimentDetected => "Negative sentiment detected",
            _ => "Unknown reason"
        };

        return additionalInfo is not null
            ? $"{baseReason}: {additionalInfo}"
            : baseReason;
    }

    private void LogHandoff(HandoffPacket packet)
    {
        logger.LogWarning(
            "CSR Handoff triggered. ConversationId: {ConversationId}, Reason: {Reason}, Intent: {Intent}",
            packet.ConversationId,
            packet.EscalationReason,
            packet.Intent);

        // In production, this would also:
        // - Send to Application Insights
        // - Queue for CSR routing system
        // - Trigger alerts if needed
    }
}
