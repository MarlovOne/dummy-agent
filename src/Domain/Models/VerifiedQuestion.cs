using System.Text.Json.Serialization;

namespace DummyAgent.Domain.Models;

public record VerifiedQuestion(
    string Id,
    string Description,
    List<string> Patterns,
    List<string> RequiredPlugins,
    [property: JsonPropertyName("requiredAuthLevel")]
    AuthenticationLevel RequiredAuthLevel = AuthenticationLevel.None,
    string? FallbackMessage = null
)
{
    /// <summary>
    /// Backward-compatible property: true if any authentication is required.
    /// </summary>
    [JsonIgnore]
    public bool RequiresAuth => RequiredAuthLevel > AuthenticationLevel.None;
}
