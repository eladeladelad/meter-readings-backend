namespace MeterSystem.Api.Application;

/// <summary>
/// Single ingestion pipeline reused for every request format: build the canonical
/// message via the injected <see cref="IReadingMessageFactory{TRequest}"/>, then publish.
/// </summary>
public sealed class IngestService<TRequest>(
    IReadingMessageFactory<TRequest> messageFactory,
    IReadingPublisher publisher)
{
    public async Task<IngestReadingsResult> IngestAsync(TRequest? request, CancellationToken cancellationToken)
    {
        if (!messageFactory.TryCreate(request, out var message, out var error))
        {
            return IngestReadingsResult.Invalid(error);
        }

        await publisher.PublishAsync(message!, cancellationToken);
        return IngestReadingsResult.Accepted();
    }
}
