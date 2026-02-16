namespace DummyAgent.Channels.Chat;

public record ChatRequest(
    string Message,
    string SessionId,
    string? UserId = null,
    string? AuthToken = null  // For future OAuth integration
);
