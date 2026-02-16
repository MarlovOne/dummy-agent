using System.Text.RegularExpressions;
using DummyAgent.Domain.Models;

namespace DummyAgent.Core.Authentication;

/// <summary>
/// In-memory implementation of authentication service for MVP.
/// Uses mock customer data for verification.
/// </summary>
public partial class InMemoryAuthenticationService : IAuthenticationService
{
    // Mock customer database for MVP
    private static readonly Dictionary<string, MockCustomer> MockCustomers = new()
    {
        ["1234567890"] = new("1234567890", "John Smith", "1234", "12345", "5678"),
        ["9876543210"] = new("9876543210", "Jane Doe", "5678", "90210", "1234"),
        ["5555555555"] = new("5555555555", "Bob Johnson", "9999", "33101", "0000"),
    };

    public Task<VerificationResult> VerifyAsync(VerificationRequest request)
    {
        // Check if we have a PIN (elevated auth attempt)
        if (!string.IsNullOrEmpty(request.Pin))
        {
            return Task.FromResult(VerifyPin(request));
        }

        // KBV verification (basic auth)
        return Task.FromResult(VerifyKbv(request));
    }

    private static VerificationResult VerifyKbv(VerificationRequest request)
    {
        if (string.IsNullOrEmpty(request.AccountNumber))
        {
            return VerificationResult.Failed("Account number is required.");
        }

        if (!MockCustomers.TryGetValue(request.AccountNumber, out var customer))
        {
            return VerificationResult.Failed("Account not found. Please verify your account number.");
        }

        // Verify with Last4SSN
        if (!string.IsNullOrEmpty(request.Last4SSN))
        {
            if (request.Last4SSN == customer.Last4SSN)
            {
                return VerificationResult.SuccessBasic(customer.AccountNumber, customer.Name);
            }
            return VerificationResult.Failed("The SSN digits provided do not match our records.");
        }

        // Verify with ZipCode
        if (!string.IsNullOrEmpty(request.ZipCode))
        {
            if (request.ZipCode == customer.ZipCode)
            {
                return VerificationResult.SuccessBasic(customer.AccountNumber, customer.Name);
            }
            return VerificationResult.Failed("The ZIP code provided does not match our records.");
        }

        return VerificationResult.Failed("Please provide either the last 4 digits of your SSN or your ZIP code.");
    }

    private static VerificationResult VerifyPin(VerificationRequest request)
    {
        if (string.IsNullOrEmpty(request.AccountNumber))
        {
            return VerificationResult.Failed("Account number is required for PIN verification.");
        }

        if (!MockCustomers.TryGetValue(request.AccountNumber, out var customer))
        {
            return VerificationResult.Failed("Account not found.");
        }

        if (request.Pin == customer.Pin)
        {
            return VerificationResult.SuccessElevated(customer.AccountNumber, customer.Name);
        }

        return VerificationResult.Failed("The PIN provided is incorrect.");
    }

    public VerificationRequest? ParseVerificationInput(string userInput, string sessionId, string channel)
    {
        var input = userInput.Trim();

        // Try to extract account number
        var accountMatch = AccountNumberRegex().Match(input);
        string? accountNumber = accountMatch.Success ? accountMatch.Groups[1].Value : null;

        // Try to extract last 4 SSN
        var ssnMatch = Last4SsnRegex().Match(input);
        string? last4Ssn = ssnMatch.Success ? ssnMatch.Groups[1].Value : null;

        // Try to extract ZIP code
        var zipMatch = ZipCodeRegex().Match(input);
        string? zipCode = zipMatch.Success ? zipMatch.Groups[1].Value : null;

        // Try to extract PIN
        var pinMatch = PinRegex().Match(input);
        string? pin = pinMatch.Success ? pinMatch.Groups[1].Value : null;

        // Return null if we couldn't extract any meaningful credentials
        if (accountNumber is null && last4Ssn is null && zipCode is null && pin is null)
        {
            return null;
        }

        return new VerificationRequest(
            SessionId: sessionId,
            Channel: channel,
            AccountNumber: accountNumber,
            Last4SSN: last4Ssn,
            ZipCode: zipCode,
            Pin: pin
        );
    }

    // Regex patterns for credential extraction
    // Account: 10-digit number, optionally preceded by "account" keyword
    [GeneratedRegex(@"(?:account\s*(?:number|#|num)?(?:\s*(?:is|:))?\s*)?(\d{10})", RegexOptions.IgnoreCase)]
    private static partial Regex AccountNumberRegex();

    // Last 4 SSN: 4 digits preceded by SSN-related keywords
    [GeneratedRegex(@"(?:ssn|social|social\s*security)(?:\s*(?:number|#|num))?(?:\s*(?:is|ends?\s*(?:in|with)|last\s*4))?(?:\s*(?:is|:))?\s*(\d{4})", RegexOptions.IgnoreCase)]
    private static partial Regex Last4SsnRegex();

    // ZIP: 5-digit number preceded by ZIP-related keywords
    [GeneratedRegex(@"(?:zip|zip\s*code|postal)(?:\s*(?:code|#))?(?:\s*(?:is|:))?\s*(\d{5})", RegexOptions.IgnoreCase)]
    private static partial Regex ZipCodeRegex();

    // PIN: 4-digit number preceded by PIN-related keywords
    [GeneratedRegex(@"(?:pin|pin\s*(?:number|#|code))(?:\s*(?:is|:))?\s*(\d{4})", RegexOptions.IgnoreCase)]
    private static partial Regex PinRegex();

    private record MockCustomer(string AccountNumber, string Name, string Last4SSN, string ZipCode, string Pin);
}
