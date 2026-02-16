using Microsoft.Extensions.Logging.Abstractions;
using DummyAgent.Core.Orchestration;
using DummyAgent.Domain.Models;

namespace DummyAgent.Tests.Unit;

public class HandoffServiceTests
{
    [Fact]
    public async Task CreateHandoffAsync_HandlesNullThread()
    {
        // Arrange
        var handoffService = new HandoffService(NullLogger<HandoffService>.Instance);
        var context = new ConversationContext("test-session");

        // Act
        var result = await handoffService.CreateHandoffAsync(
            "test-session",
            "Help me",
            context,
            thread: null,
            EscalationReason.NoIntentMatch);

        // Assert
        Assert.NotNull(result);
        Assert.Contains("not quite sure", result.Text);
    }

    [Fact]
    public async Task CreateHandoffAsync_ReturnsCorrectMessage_ForCustomerRequest()
    {
        // Arrange
        var handoffService = new HandoffService(NullLogger<HandoffService>.Instance);
        var context = new ConversationContext("test-session");

        // Act
        var result = await handoffService.CreateHandoffAsync(
            "test-session",
            "I want to speak to someone",
            context,
            thread: null,
            EscalationReason.CustomerRequest);

        // Assert
        Assert.Contains("representative", result.Text);
    }
}
