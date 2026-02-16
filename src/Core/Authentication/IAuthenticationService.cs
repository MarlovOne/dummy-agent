using DummyAgent.Domain.Models;

namespace DummyAgent.Core.Authentication;

/// <summary>
/// Service for verifying customer identity and managing authentication state.
/// </summary>
public interface IAuthenticationService
{
    /// <summary>
    /// Attempts to verify a customer using the provided credentials.
    /// </summary>
    Task<VerificationResult> VerifyAsync(VerificationRequest request);

    /// <summary>
    /// Attempts to parse verification credentials from natural language user input.
    /// Returns null if no credentials are detected.
    /// </summary>
    VerificationRequest? ParseVerificationInput(string userInput, string sessionId, string channel);
}
