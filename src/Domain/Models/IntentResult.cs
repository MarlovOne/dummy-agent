namespace DummyAgent.Domain.Models;

public record IntentResult(
    VerifiedQuestion? MatchedQuestion,
    bool IsMatch,
    double Confidence
);
