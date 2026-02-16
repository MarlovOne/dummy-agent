namespace DummyAgent.Channels.Voice;

using DummyAgent.Channels.Base;
using DummyAgent.Domain.Models;

public class VoiceAdapter : IChannelAdapter<VoiceRequest, VoiceResponse>
{
    private const string ChannelName = "voice";

    public CanonicalMessage ToCanonicalMessage(VoiceRequest request)
    {
        var metadata = new Dictionary<string, string>();
        if (request.CallerId is not null)
        {
            metadata["callerId"] = request.CallerId;
        }
        if (request.IvrPin is not null)
        {
            metadata["ivrPin"] = request.IvrPin;
        }
        if (request.VerifiedAni is not null)
        {
            metadata["verifiedAni"] = request.VerifiedAni;
        }

        return new CanonicalMessage(
            Text: request.TranscribedText,
            Channel: ChannelName,
            SessionId: request.CallId,
            Metadata: metadata.Count > 0 ? metadata : null
        );
    }

    public VoiceResponse FromCanonicalResponse(CanonicalResponse response)
    {
        // Stub: returns text for TTS, no call termination logic yet
        return new VoiceResponse(
            TextToSpeak: response.Text,
            EndCall: false
        );
    }
}
