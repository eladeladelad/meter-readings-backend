using MeterSystem.Shared.Models;
using MeterSystem.Worker.Application;
using Xunit;

namespace MeterSystem.Tests;

public sealed class ReadingProcessorTests
{
    [Fact]
    public async Task ProcessAsync_ForwardsMeterAndReadingsToRepository()
    {
        var repository = new FakeMeterReadingsRepository();
        var processor = new ReadingProcessor(repository);

        var readings = new List<ReadingEntry>
        {
            new(new DateTime(2026, 3, 18, 10, 0, 0, DateTimeKind.Utc), 1234.51),
            new(new DateTime(2026, 3, 18, 10, 15, 0, DateTimeKind.Utc), 1234.56),
        };
        var message = new MeterReadingMessage(12345, readings);

        await processor.ProcessAsync(message, CancellationToken.None);

        Assert.Single(repository.Saved);
        Assert.Equal(12345, repository.Saved[0].MeterNumber);
        Assert.Equal(2, repository.Saved[0].Readings.Count);
    }
}
