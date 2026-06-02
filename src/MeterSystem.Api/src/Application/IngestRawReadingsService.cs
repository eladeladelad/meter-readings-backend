namespace MeterSystem.Api.Application;

public sealed class IngestRawReadingsService(
    IRawReadingsParser parser,
    IReadingPublisher publisher)
{
    public async Task<IngestReadingsResult> IngestAsync(Shared.Models.RawReadingsRequest? request, CancellationToken cancellationToken)
    {
        if (!parser.TryParse(request, out var message, out var error))
        {
            return IngestReadingsResult.Invalid(error);
        }

        await publisher.PublishAsync(message!, cancellationToken);
        return IngestReadingsResult.Accepted();
    }
}
