using System.Text.Json;
using System.Text.Json.Serialization;
using DummyAgent.Domain.Models;

namespace DummyAgent.Core.Orchestration;

public class VerifiedQuestionRegistry
{
    private readonly List<VerifiedQuestion> _questions;

    public VerifiedQuestionRegistry(string jsonPath)
    {
        var json = File.ReadAllText(jsonPath);
        _questions = JsonSerializer.Deserialize<List<VerifiedQuestion>>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
        }) ?? [];
    }

    public VerifiedQuestion? Match(string userInput)
    {
        var normalized = userInput.ToLowerInvariant().Trim();

        return _questions.FirstOrDefault(q =>
            q.Patterns.Any(p => normalized.Contains(p.ToLowerInvariant())));
    }
}
