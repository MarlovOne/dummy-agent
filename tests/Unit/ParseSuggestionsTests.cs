using DummyAgent.Core.Orchestration;

namespace DummyAgent.Tests.Unit;

public class ParseSuggestionsTests
{
    [Fact]
    public void ParseJsonResponse_WithValidJson_ExtractsResponseAndSuggestions()
    {
        // Arrange
        var response = """
            {"response": "Your current account balance is $150.00. Your payment is due on February 15th.", "suggestions": ["View payment history", "Set up AutoPay", "Check usage details"]}
            """;

        // Act
        var (text, suggestions) = AgentOrchestrator.ParseJsonResponse(response);

        // Assert
        Assert.Equal("Your current account balance is $150.00. Your payment is due on February 15th.", text);
        Assert.Equal(3, suggestions.Count);
        Assert.Equal("View payment history", suggestions[0]);
        Assert.Equal("Set up AutoPay", suggestions[1]);
        Assert.Equal("Check usage details", suggestions[2]);
    }

    [Fact]
    public void ParseJsonResponse_WithNoSuggestions_ReturnsEmptyList()
    {
        // Arrange
        var response = """{"response": "Your current account balance is $150.00."}""";

        // Act
        var (text, suggestions) = AgentOrchestrator.ParseJsonResponse(response);

        // Assert
        Assert.Equal("Your current account balance is $150.00.", text);
        Assert.Empty(suggestions);
    }

    [Fact]
    public void ParseJsonResponse_WithCaseInsensitiveProperties_ExtractsSuggestions()
    {
        // Arrange
        var response = """
            {"Response": "Your balance is $100.", "Suggestions": ["Check payment history", "View rate plan"]}
            """;

        // Act
        var (text, suggestions) = AgentOrchestrator.ParseJsonResponse(response);

        // Assert
        Assert.Equal("Your balance is $100.", text);
        Assert.Equal(2, suggestions.Count);
        Assert.Equal("Check payment history", suggestions[0]);
        Assert.Equal("View rate plan", suggestions[1]);
    }

    [Fact]
    public void ParseJsonResponse_WithNullSuggestions_ReturnsEmptyList()
    {
        // Arrange
        var response = """{"response": "Your payment was processed.", "suggestions": null}""";

        // Act
        var (text, suggestions) = AgentOrchestrator.ParseJsonResponse(response);

        // Assert
        Assert.Equal("Your payment was processed.", text);
        Assert.Empty(suggestions);
    }

    [Fact]
    public void ParseJsonResponse_WithMoreThanThreeSuggestions_TakesOnlyThree()
    {
        // Arrange
        var response = """
            {"response": "Here is your info.", "suggestions": ["Option 1", "Option 2", "Option 3", "Option 4", "Option 5"]}
            """;

        // Act
        var (text, suggestions) = AgentOrchestrator.ParseJsonResponse(response);

        // Assert
        Assert.Equal(3, suggestions.Count);
        Assert.Equal("Option 1", suggestions[0]);
        Assert.Equal("Option 2", suggestions[1]);
        Assert.Equal("Option 3", suggestions[2]);
    }

    [Fact]
    public void ParseJsonResponse_WithInvalidJson_ReturnsEmptyList()
    {
        // Arrange - plain text, not JSON
        var response = "Your current account balance is $150.00.";

        // Act
        var (text, suggestions) = AgentOrchestrator.ParseJsonResponse(response);

        // Assert - falls back to plain text with no suggestions
        Assert.Equal("Your current account balance is $150.00.", text);
        Assert.Empty(suggestions);
    }

    [Fact]
    public void ParseJsonResponse_WithEmptyResponse_ReturnsEmptyList()
    {
        // Arrange
        var response = """{"response": "", "suggestions": []}""";

        // Act
        var (text, suggestions) = AgentOrchestrator.ParseJsonResponse(response);

        // Assert
        Assert.Equal("", text);
        Assert.Empty(suggestions);
    }

    [Fact]
    public void ParseJsonResponse_WithMalformedJson_FallsBackToPlainText()
    {
        // Arrange
        var response = """{"response": "Missing closing brace""";

        // Act
        var (text, suggestions) = AgentOrchestrator.ParseJsonResponse(response);

        // Assert - falls back to plain text with no suggestions
        Assert.Equal(response, text);
        Assert.Empty(suggestions);
    }

    [Fact]
    public void JsonStreamParser_SingleChunk_ExtractsResponseText()
    {
        // Arrange
        var parser = new JsonResponseStreamParser();
        var json = """{"response": "Your balance is $150.", "suggestions": ["View history"]}""";

        // Act
        var result = parser.ProcessChunk(json);

        // Assert
        Assert.Equal("Your balance is $150.", result);
    }

    [Fact]
    public void JsonStreamParser_MultipleChunks_ExtractsResponseTextIncrementally()
    {
        // Arrange
        var parser = new JsonResponseStreamParser();

        // Act - simulate streaming chunks
        var result1 = parser.ProcessChunk("""{"resp""");
        var result2 = parser.ProcessChunk("""onse": "Your """);
        var result3 = parser.ProcessChunk("""balance is """);
        var result4 = parser.ProcessChunk("""$150.", "suggestions": []}""");

        // Assert
        Assert.Equal("", result1); // Still looking for "response" key
        Assert.Equal("Your ", result2); // Found start, streaming text
        Assert.Equal("balance is ", result3); // Continuing to stream
        Assert.Equal("$150.", result4); // Final chunk before closing quote
    }

    [Fact]
    public void JsonStreamParser_HandlesEscapedQuotes()
    {
        // Arrange
        var parser = new JsonResponseStreamParser();
        var json = """{"response": "He said \"hello\" to me.", "suggestions": []}""";

        // Act
        var result = parser.ProcessChunk(json);

        // Assert
        Assert.Equal("He said \"hello\" to me.", result);
    }

    [Fact]
    public void JsonStreamParser_HandlesNewlines()
    {
        // Arrange
        var parser = new JsonResponseStreamParser();
        var json = """{"response": "Line 1\nLine 2", "suggestions": []}""";

        // Act
        var result = parser.ProcessChunk(json);

        // Assert
        Assert.Equal("Line 1\nLine 2", result);
    }

    [Fact]
    public void JsonStreamParser_IgnoresSubsequentChunksAfterCompletion()
    {
        // Arrange
        var parser = new JsonResponseStreamParser();

        // Act
        var result1 = parser.ProcessChunk("""{"response": "Done", "suggestions": []}""");
        var result2 = parser.ProcessChunk("""more stuff""");

        // Assert
        Assert.Equal("Done", result1);
        Assert.Equal("", result2); // Ignored after completion
    }
}
