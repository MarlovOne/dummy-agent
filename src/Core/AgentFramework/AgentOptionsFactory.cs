using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using DummyAgent.Domain.Models;

namespace DummyAgent.Core.AgentFramework;

public class AgentOptionsFactory
{
    public ChatClientAgentRunOptions CreateOptions(VerifiedQuestion? question)
    {
        var chatOptions = new ChatOptions
        {
            ResponseFormat = ChatResponseFormat.Json
        };

        // Factual questions need lower temperature for accuracy
        if (question?.Id is string id && (id.Contains("balance") || id.Contains("usage") || id.Contains("payment")))
        {
            chatOptions.Temperature = 0.1f;
            chatOptions.MaxOutputTokens = 300;
        }
        // Unmatched questions can be more conversational
        else if (question is null)
        {
            chatOptions.Temperature = 0.7f;
            chatOptions.MaxOutputTokens = 500;
        }
        // Default for other verified questions
        else
        {
            chatOptions.Temperature = 0.3f;
            chatOptions.MaxOutputTokens = 400;
        }

        return new ChatClientAgentRunOptions(chatOptions);
    }
}
