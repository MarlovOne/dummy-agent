namespace DummyAgent.Channels.Voice;

public record VoiceResponse(
    string TextToSpeak,
    bool EndCall = false
);
