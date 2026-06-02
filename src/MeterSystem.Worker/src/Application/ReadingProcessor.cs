using MeterSystem.Shared.Models;

namespace MeterSystem.Worker.Application;

public sealed class ReadingProcessor(IMeterReadingsRepository repository) : IReadingProcessor
{
    public Task ProcessAsync(MeterReadingMessage message, CancellationToken cancellationToken) =>
        repository.SaveReadingsAsync(message.MeterNumber, message.Readings, cancellationToken);
}
