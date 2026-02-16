namespace DummyAgent.Domain.Models;

/// <summary>
/// Credentials detected from user input, pending verification.
/// </summary>
public record PendingCredentials(
    string? AccountNumber = null,
    string? Last4Ssn = null,
    string? ZipCode = null,
    string? Pin = null
)
{
    public bool HasAny => AccountNumber is not null || Last4Ssn is not null ||
                          ZipCode is not null || Pin is not null;

    public PendingCredentials MergeWith(PendingCredentials? other)
    {
        if (other is null) return this;
        return new PendingCredentials(
            AccountNumber: other.AccountNumber ?? AccountNumber,
            Last4Ssn: other.Last4Ssn ?? Last4Ssn,
            ZipCode: other.ZipCode ?? ZipCode,
            Pin: other.Pin ?? Pin
        );
    }
}

public record ConversationContext(
    string SessionId,
    string? BillerId = null,
    string? AccountId = null,
    AuthenticationLevel AuthLevel = AuthenticationLevel.None,
    string? VerifiedCustomerName = null,
    DateTime? AuthenticatedAt = null,
    string? AuthenticationMethod = null,
    PendingCredentials? PendingCredentials = null,
    bool AwaitingCredentials = false,
    AuthenticationLevel RequiredAuthLevel = AuthenticationLevel.None,
    string? LastActiveAgentId = null
)
{
    /// <summary>
    /// Backward-compatible property: true if authenticated at Basic level or higher.
    /// </summary>
    public bool IsAuthenticated => AuthLevel >= AuthenticationLevel.Basic;

    /// <summary>
    /// Creates a new context with updated authentication info.
    /// </summary>
    public ConversationContext WithAuthentication(
        AuthenticationLevel level,
        string accountId,
        string customerName,
        string method) =>
        this with
        {
            AuthLevel = level,
            AccountId = accountId,
            VerifiedCustomerName = customerName,
            AuthenticatedAt = DateTime.UtcNow,
            AuthenticationMethod = method,
            PendingCredentials = null, // Clear pending credentials after successful auth
            AwaitingCredentials = false,
            RequiredAuthLevel = AuthenticationLevel.None // Clear requirement after successful auth
        };

    /// <summary>
    /// Merges new detected credentials with existing pending credentials.
    /// </summary>
    public ConversationContext WithPendingCredentials(PendingCredentials? detected)
    {
        if (detected is null || !detected.HasAny) return this;
        var merged = (PendingCredentials ?? new PendingCredentials()).MergeWith(detected);
        return this with { PendingCredentials = merged };
    }
}
