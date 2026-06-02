using MeterSystem.Shared.Models;

namespace MeterSystem.Api.Application;

public sealed class IngestReadingsService(
    IReadingRequestValidator validator,
    IReadingPublisher publisher)
{
    public async Task<IngestReadingsResult> IngestAsync(ReadingsRequest? request, CancellationToken cancellationToken)
    {
        if (!validator.TryValidate(request, out var message, out var error))
        {
            return IngestReadingsResult.Invalid(error);
        }

        await publisher.PublishAsync(message!, cancellationToken);
        return IngestReadingsResult.Accepted();
    }
}

public sealed class IngestReadingsResult
{
    public bool IsValid { get; private init; }

    public string? Error { get; private init; }

    public static IngestReadingsResult Invalid(string error) =>
        new() { IsValid = false, Error = error };

    public static IngestReadingsResult Accepted() =>
        new() { IsValid = true };
}
