namespace DummyAgent.Channels.Voice;

public record VoiceRequest(
    string TranscribedText,
    string CallId,
    string? CallerId = null,
    string? IvrPin = null,      // PIN entered via IVR keypad
    string? VerifiedAni = null  // ANI verified against account on file
);
