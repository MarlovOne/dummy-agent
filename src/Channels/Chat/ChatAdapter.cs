namespace DummyAgent.Channels.Chat;

using DummyAgent.Channels.Base;
using DummyAgent.Domain.Models;

public class ChatAdapter : IChannelAdapter<ChatRequest, ChatResponse>
{
    private const string ChannelName = "chat";

    public CanonicalMessage ToCanonicalMessage(ChatRequest request)
    {
        var metadata = new Dictionary<string, string>();
        if (request.UserId is not null)
        {
            metadata["userId"] = request.UserId;
        }
        if (request.AuthToken is not null)
        {
            metadata["authToken"] = request.AuthToken;
        }

        return new CanonicalMessage(
            Text: request.Message,
            Channel: ChannelName,
            SessionId: request.SessionId,
            Metadata: metadata.Count > 0 ? metadata : null
        );
    }

    public ChatResponse FromCanonicalResponse(CanonicalResponse response)
    {
        return new ChatResponse(
            Message: response.Text,
            QuickReplies: response.Suggestions,
            AgentName: MapAgentName(response.AgentId)
        );
    }

    public static string? MapAgentName(string? agentId) => agentId switch
    {
        "orchestrator" => "DummyAgent Assistant",
        "auth_agent" => "Identity Verification",
        "specialized_agent" => "Account Specialist",
        _ => null
    };
}
