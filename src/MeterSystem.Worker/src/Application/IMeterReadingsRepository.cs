using MeterSystem.Shared.Models;

namespace MeterSystem.Worker.Application;

public interface IMeterReadingsRepository
{
    Task SaveReadingsAsync(long meterNumber, IReadOnlyList<ReadingEntry> readings, CancellationToken cancellationToken);
}
