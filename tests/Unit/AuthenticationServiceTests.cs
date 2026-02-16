using DummyAgent.Core.Authentication;
using DummyAgent.Domain.Models;

namespace DummyAgent.Tests.Unit;

public class AuthenticationServiceTests
{
    private readonly InMemoryAuthenticationService _authService = new();

    [Fact]
    public async Task VerifyAsync_ValidKbvWithSsn_ReturnsBasicAuth()
    {
        var request = new VerificationRequest(
            SessionId: "test",
            Channel: "chat",
            AccountNumber: "1234567890",
            Last4SSN: "1234"
        );

        var result = await _authService.VerifyAsync(request);

        Assert.True(result.Success);
        Assert.Equal(AuthenticationLevel.Basic, result.GrantedLevel);
        Assert.Equal("1234567890", result.AccountId);
        Assert.Equal("John Smith", result.CustomerName);
    }

    [Fact]
    public async Task VerifyAsync_ValidKbvWithZip_ReturnsBasicAuth()
    {
        var request = new VerificationRequest(
            SessionId: "test",
            Channel: "chat",
            AccountNumber: "9876543210",
            ZipCode: "90210"
        );

        var result = await _authService.VerifyAsync(request);

        Assert.True(result.Success);
        Assert.Equal(AuthenticationLevel.Basic, result.GrantedLevel);
        Assert.Equal("Jane Doe", result.CustomerName);
    }

    [Fact]
    public async Task VerifyAsync_ValidPin_ReturnsElevatedAuth()
    {
        var request = new VerificationRequest(
            SessionId: "test",
            Channel: "chat",
            AccountNumber: "1234567890",
            Pin: "5678"
        );

        var result = await _authService.VerifyAsync(request);

        Assert.True(result.Success);
        Assert.Equal(AuthenticationLevel.Elevated, result.GrantedLevel);
        Assert.Equal("John Smith", result.CustomerName);
    }

    [Fact]
    public async Task VerifyAsync_InvalidSsn_ReturnsFailed()
    {
        var request = new VerificationRequest(
            SessionId: "test",
            Channel: "chat",
            AccountNumber: "1234567890",
            Last4SSN: "9999"  // Wrong SSN
        );

        var result = await _authService.VerifyAsync(request);

        Assert.False(result.Success);
        Assert.Equal(AuthenticationLevel.None, result.GrantedLevel);
        Assert.Contains("SSN", result.FailureReason);
    }

    [Fact]
    public async Task VerifyAsync_InvalidPin_ReturnsFailed()
    {
        var request = new VerificationRequest(
            SessionId: "test",
            Channel: "chat",
            AccountNumber: "1234567890",
            Pin: "0000"  // Wrong PIN
        );

        var result = await _authService.VerifyAsync(request);

        Assert.False(result.Success);
        Assert.Equal(AuthenticationLevel.None, result.GrantedLevel);
        Assert.Contains("PIN", result.FailureReason);
    }

    [Fact]
    public async Task VerifyAsync_UnknownAccount_ReturnsFailed()
    {
        var request = new VerificationRequest(
            SessionId: "test",
            Channel: "chat",
            AccountNumber: "0000000000",
            Last4SSN: "1234"
        );

        var result = await _authService.VerifyAsync(request);

        Assert.False(result.Success);
        Assert.Contains("not found", result.FailureReason);
    }

    [Fact]
    public void ParseVerificationInput_AccountAndSsn_ExtractsCredentials()
    {
        var input = "My account is 1234567890 and SSN ends in 1234";

        var request = _authService.ParseVerificationInput(input, "test", "chat");

        Assert.NotNull(request);
        Assert.Equal("1234567890", request.AccountNumber);
        Assert.Equal("1234", request.Last4SSN);
    }

    [Fact]
    public void ParseVerificationInput_AccountAndZip_ExtractsCredentials()
    {
        var input = "Account 9876543210, zip code 90210";

        var request = _authService.ParseVerificationInput(input, "test", "chat");

        Assert.NotNull(request);
        Assert.Equal("9876543210", request.AccountNumber);
        Assert.Equal("90210", request.ZipCode);
    }

    [Fact]
    public void ParseVerificationInput_PinOnly_ExtractsPin()
    {
        var input = "PIN is 5678";

        var request = _authService.ParseVerificationInput(input, "test", "chat");

        Assert.NotNull(request);
        Assert.Equal("5678", request.Pin);
    }

    [Fact]
    public void ParseVerificationInput_NoCredentials_ReturnsNull()
    {
        var input = "What is my balance?";

        var request = _authService.ParseVerificationInput(input, "test", "chat");

        Assert.Null(request);
    }
}
