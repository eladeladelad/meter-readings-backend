using MeterSystem.Api.Application;
using MeterSystem.Shared.Models;
using MeterSystem.Worker.Application;

namespace MeterSystem.Tests;

public sealed class FakeReadingPublisher : IReadingPublisher
{
    public List<MeterReadingMessage> Published { get; } = [];

    public Task PublishAsync(MeterReadingMessage message, CancellationToken cancellationToken)
    {
        Published.Add(message);
        return Task.CompletedTask;
    }
}

public sealed class FakeMeterReadingsRepository : IMeterReadingsRepository
{
    public List<(long MeterNumber, IReadOnlyList<ReadingEntry> Readings)> Saved { get; } = [];

    public Task SaveReadingsAsync(long meterNumber, IReadOnlyList<ReadingEntry> readings, CancellationToken cancellationToken)
    {
        Saved.Add((meterNumber, readings));
        return Task.CompletedTask;
    }
}
