using MeterSystem.Api.Application;
using MeterSystem.Shared.Models;
using Xunit;

namespace MeterSystem.Tests;

public sealed class IngestReadingsServiceTests
{
    [Fact]
    public async Task IngestAsync_ValidRequest_PublishesAndAccepts()
    {
        var publisher = new FakeReadingPublisher();
        var service = new IngestService<ReadingsRequest>(new ReadingRequestValidator(), publisher);

        var request = new ReadingsRequest
        {
            MeterNumber = 12345,
            Readings = new Dictionary<string, double> { ["2026-03-18T10:15:00Z"] = 1234.56 },
        };

        var result = await service.IngestAsync(request, CancellationToken.None);

        Assert.True(result.IsValid);
        Assert.Single(publisher.Published);
        Assert.Equal(12345, publisher.Published[0].MeterNumber);
    }

    [Fact]
    public async Task IngestAsync_InvalidRequest_DoesNotPublish()
    {
        var publisher = new FakeReadingPublisher();
        var service = new IngestService<ReadingsRequest>(new ReadingRequestValidator(), publisher);

        var result = await service.IngestAsync(null, CancellationToken.None);

        Assert.False(result.IsValid);
        Assert.NotNull(result.Error);
        Assert.Empty(publisher.Published);
    }
}
