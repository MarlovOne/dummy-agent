namespace DummyAgent.Domain.Models;

/// <summary>
/// Represents the level of authentication/verification for a session.
/// </summary>
public enum AuthenticationLevel
{
    /// <summary>
    /// No authentication - public FAQ/RAG queries only.
    /// </summary>
    None = 0,

    /// <summary>
    /// Basic authentication via KBV (account + last 4 SSN or ZIP).
    /// Grants read-only access to account data.
    /// </summary>
    Basic = 1,

    /// <summary>
    /// Elevated authentication via PIN or stronger verification.
    /// Required for sensitive operations like AutoPay enrollment.
    /// </summary>
    Elevated = 2
}
