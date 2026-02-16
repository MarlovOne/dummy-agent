using DummyAgent.Domain.Models;

namespace DummyAgent.Core.Orchestration;

public interface IOrchestrator
{
    Task<CanonicalResponse> ProcessAsync(CanonicalMessage message);

    IAsyncEnumerable<StreamingUpdate> ProcessStreamingAsync(
        CanonicalMessage message,
        CancellationToken cancellationToken = default);
}
