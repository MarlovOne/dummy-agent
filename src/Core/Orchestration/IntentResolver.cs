using DummyAgent.Domain.Models;

namespace DummyAgent.Core.Orchestration;

public class IntentResolver(VerifiedQuestionRegistry registry)
{
    public IntentResult Resolve(string userInput)
    {
        if (string.IsNullOrWhiteSpace(userInput))
        {
            return new IntentResult(null, false, 0.0);
        }

        var matched = registry.Match(userInput);

        if (matched is null)
        {
            return new IntentResult(null, false, 0.0);
        }

        var confidence = CalculateConfidence(userInput, matched);

        return new IntentResult(matched, true, confidence);
    }

    private static double CalculateConfidence(string userInput, VerifiedQuestion question)
    {
        var normalized = userInput.ToLowerInvariant().Trim();
        var matchedPatterns = question.Patterns
            .Count(p => normalized.Contains(p.ToLowerInvariant()));

        var patternCoverage = (double)matchedPatterns / question.Patterns.Count;

        // Simple confidence: more patterns matched = higher confidence
        // Could be enhanced with fuzzy matching, embeddings, etc.
        return Math.Min(1.0, 0.5 + (patternCoverage * 0.5));
    }
}
