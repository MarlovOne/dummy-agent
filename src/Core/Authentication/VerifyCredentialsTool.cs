using System.ComponentModel;
using Microsoft.Extensions.Logging;
using DummyAgent.Core.Orchestration;
using DummyAgent.Domain.Models;

namespace DummyAgent.Core.Authentication;

/// <summary>
/// Tool for the AuthAgent to verify customer credentials.
/// On success, updates the conversation store with authentication level and customer info.
/// </summary>
public class VerifyCredentialsTool(
    IAuthenticationService authService,
    InMemoryConversationStore conversationStore,
    ILogger<VerifyCredentialsTool> logger)
{
    /// <summary>
    /// The current session ID, set before workflow execution.
    /// </summary>
    public string? CurrentSessionId { get; set; }

    /// <summary>
    /// Verify customer credentials and authenticate the user.
    /// </summary>
    /// <param name="accountNumber">10-digit account number</param>
    /// <param name="last4Ssn">Last 4 digits of SSN (optional if zipCode provided)</param>
    /// <param name="zipCode">ZIP code on file (optional if last4Ssn provided)</param>
    /// <param name="pin">4-digit PIN for elevated access (optional)</param>
    /// <returns>Verification result with success status and customer info if successful</returns>
    [Description("Verify customer credentials. Returns success with customer name, or failure with reason.")]
    public async Task<VerifyCredentialsResult> VerifyCredentials(
        [Description("10-digit account number")] string accountNumber,
        [Description("Last 4 digits of SSN (optional if zip provided)")] string? last4Ssn = null,
        [Description("ZIP code on file (optional if SSN provided)")] string? zipCode = null,
        [Description("4-digit PIN for elevated access (optional)")] string? pin = null)
    {
        logger.LogInformation(
            "[VerifyCredentialsTool] Verifying credentials - Account: {Account}, SSN provided: {HasSsn}, ZIP provided: {HasZip}, PIN provided: {HasPin}",
            accountNumber,
            !string.IsNullOrEmpty(last4Ssn),
            !string.IsNullOrEmpty(zipCode),
            !string.IsNullOrEmpty(pin));

        var request = new VerificationRequest(
            SessionId: CurrentSessionId ?? "workflow",
            Channel: "workflow",
            AccountNumber: accountNumber,
            Last4SSN: last4Ssn,
            ZipCode: zipCode,
            Pin: pin);

        var result = await authService.VerifyAsync(request);

        if (result.Success)
        {
            logger.LogInformation(
                "[VerifyCredentialsTool] Verification succeeded for {CustomerName} at level {Level}",
                result.CustomerName,
                result.GrantedLevel);

            // Update the conversation store with authentication info
            if (CurrentSessionId is not null)
            {
                var context = conversationStore.GetOrCreate(CurrentSessionId);
                var updatedContext = context.WithAuthentication(
                    result.GrantedLevel,
                    result.AccountId ?? "",
                    result.CustomerName ?? "",
                    "KBA");
                conversationStore.Update(CurrentSessionId, updatedContext);

                logger.LogDebug(
                    "[VerifyCredentialsTool] Updated conversation store for session {SessionId}",
                    CurrentSessionId);
            }

            return new VerifyCredentialsResult(
                Success: true,
                CustomerName: result.CustomerName,
                GrantedLevel: result.GrantedLevel.ToString(),
                FailureReason: null);
        }

        logger.LogWarning(
            "[VerifyCredentialsTool] Verification failed: {Reason}",
            result.FailureReason);

        return new VerifyCredentialsResult(
            Success: false,
            CustomerName: null,
            GrantedLevel: null,
            FailureReason: result.FailureReason);
    }
}

/// <summary>
/// Result of a credential verification attempt.
/// </summary>
public record VerifyCredentialsResult(
    bool Success,
    string? CustomerName,
    string? GrantedLevel,
    string? FailureReason
);
