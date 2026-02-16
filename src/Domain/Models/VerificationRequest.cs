namespace DummyAgent.Domain.Models;

/// <summary>
/// Request to verify a customer's identity.
/// </summary>
public record VerificationRequest(
    string SessionId,
    string Channel,
    string? AccountNumber = null,
    string? Last4SSN = null,
    string? ZipCode = null,
    string? Pin = null
);

/// <summary>
/// Result of a verification attempt.
/// </summary>
public record VerificationResult(
    bool Success,
    AuthenticationLevel GrantedLevel,
    string? AccountId = null,
    string? CustomerName = null,
    string? FailureReason = null
)
{
    public static VerificationResult Failed(string reason) =>
        new(Success: false, GrantedLevel: AuthenticationLevel.None, FailureReason: reason);

    public static VerificationResult SuccessBasic(string accountId, string customerName) =>
        new(Success: true, GrantedLevel: AuthenticationLevel.Basic, AccountId: accountId, CustomerName: customerName);

    public static VerificationResult SuccessElevated(string accountId, string customerName) =>
        new(Success: true, GrantedLevel: AuthenticationLevel.Elevated, AccountId: accountId, CustomerName: customerName);
}
