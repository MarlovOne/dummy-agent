namespace DummyAgent.Domain.Models;

public record CanonicalMessage(
string Text,
string Channel,
string SessionId,
Dictionary<string, string>? Metadata = null
);
