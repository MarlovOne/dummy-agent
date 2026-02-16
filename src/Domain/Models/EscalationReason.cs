namespace DummyAgent.Domain.Models;

public enum EscalationReason
{
    NoIntentMatch,
    PluginFailure,
    AuthenticationRequired,
    CustomerRequest,
    SentimentDetected
}
