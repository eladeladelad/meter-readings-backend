using MeterSystem.Api.Application;
using MeterSystem.Shared.Models;
using Xunit;

namespace MeterSystem.Tests;

public sealed class ReadingRequestValidatorTests
{
    private readonly ReadingRequestValidator _validator = new();

    [Fact]
    public void TryValidate_NullRequest_ReturnsFalse()
    {
        var ok = _validator.TryValidate(null, out var message, out var error);

        Assert.False(ok);
        Assert.Null(message);
        Assert.NotEmpty(error);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void TryValidate_NonPositiveMeterNumber_ReturnsFalse(long meterNumber)
    {
        var request = new ReadingsRequest
        {
            MeterNumber = meterNumber,
            Readings = new Dictionary<string, double> { ["2026-03-18T10:15:00Z"] = 1.0 },
        };

        var ok = _validator.TryValidate(request, out _, out var error);

        Assert.False(ok);
        Assert.Contains("meter_number", error);
    }

    [Fact]
    public void TryValidate_EmptyReadings_ReturnsFalse()
    {
        var request = new ReadingsRequest
        {
            MeterNumber = 12345,
            Readings = new Dictionary<string, double>(),
        };

        var ok = _validator.TryValidate(request, out _, out var error);

        Assert.False(ok);
        Assert.Contains("readings", error);
    }

    [Fact]
    public void TryValidate_InvalidTimestamp_ReturnsFalse()
    {
        var request = new ReadingsRequest
        {
            MeterNumber = 12345,
            Readings = new Dictionary<string, double> { ["not-a-date"] = 1.0 },
        };

        var ok = _validator.TryValidate(request, out _, out var error);

        Assert.False(ok);
        Assert.Contains("invalid timestamp", error);
    }

    [Fact]
    public void TryValidate_ValidRequest_MapsAllReadingsAsUtc()
    {
        var request = new ReadingsRequest
        {
            MeterNumber = 12345,
            Readings = new Dictionary<string, double>
            {
                ["2026-03-18T10:15:00Z"] = 1234.56,
                ["2026-03-18T10:00:00Z"] = 1234.51,
            },
        };

        var ok = _validator.TryValidate(request, out var message, out var error);

        Assert.True(ok);
        Assert.Equal(string.Empty, error);
        Assert.NotNull(message);
        Assert.Equal(12345, message!.MeterNumber);
        Assert.Equal(2, message.Readings.Count);
        Assert.All(message.Readings, r => Assert.Equal(DateTimeKind.Utc, r.ValueAt.Kind));
    }

    [Fact]
    public void TryValidate_OutOfOrderTimestamps_PreservesAllEntries()
    {
        var request = new ReadingsRequest
        {
            MeterNumber = 1,
            Readings = new Dictionary<string, double>
            {
                ["2026-03-18T10:15:00Z"] = 2.0,
                ["2026-03-18T10:00:00Z"] = 1.0,
            },
        };

        var ok = _validator.TryValidate(request, out var message, out _);

        Assert.True(ok);
        Assert.Contains(message!.Readings, r => r.Value == 1.0);
        Assert.Contains(message.Readings, r => r.Value == 2.0);
    }
}
