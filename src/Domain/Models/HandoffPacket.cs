namespace DummyAgent.Domain.Models;

public record HandoffPacket(
    string ConversationId,
    string? CustomerId,
    string? AccountNumber,
    string? Intent,
    string? Sentiment,
    string? MatchedQuestion,
    string? CustomerContext,
    string EscalationReason
);
