namespace DummyAgent.Channels.Base;

using DummyAgent.Domain.Models;

public interface IChannelAdapter<TRequest, TResponse>
{
    CanonicalMessage ToCanonicalMessage(TRequest request);
    TResponse FromCanonicalResponse(CanonicalResponse response);
}
