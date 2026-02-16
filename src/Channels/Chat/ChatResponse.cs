namespace DummyAgent.Channels.Chat;

public record ChatResponse(
    string Message,
    List<string>? QuickReplies = null,
    string? AgentName = null
);
