namespace DummyAgent.Domain.Models;

public record CanonicalResponse(
    string Text,
    List<string>? Suggestions = null,
    string? AgentId = null
);

public record StreamingUpdate(
    string? Text = null,
    List<string>? Suggestions = null,
    bool IsDone = false,
    string? AgentId = null
);
