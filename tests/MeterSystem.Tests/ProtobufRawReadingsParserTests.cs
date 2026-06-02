using MeterSystem.Api.Infrastructure.Parsing;
using MeterSystem.Shared.Models;
using Xunit;

namespace MeterSystem.Tests;

public sealed class ProtobufRawReadingsParserTests
{
    private const string SampleData = "ChEKBgik9unNBhEK16NwPUqTQAoRCgYIoO/pzQYR16NwPQpKk0A=";

    private readonly ProtobufRawReadingsParser _parser = new();

    [Fact]
    public void TryCreate_SpecSample_DecodesToExpectedReadings()
    {
        var request = new RawReadingsRequest { MeterNumber = 12345, Data = SampleData };

        var ok = _parser.TryCreate(request, out var message, out var error);

        Assert.True(ok, error);
        Assert.NotNull(message);
        Assert.Equal(12345, message!.MeterNumber);
        Assert.Equal(2, message.Readings.Count);

        var values = message.Readings.Select(r => r.Value).ToList();
        Assert.Contains(1234.56, values);
        Assert.Contains(1234.51, values);

        var timestamps = message.Readings.Select(r => r.ValueAt.ToUniversalTime()).ToList();
        Assert.Contains(new DateTime(2026, 3, 18, 10, 15, 0, DateTimeKind.Utc), timestamps);
        Assert.Contains(new DateTime(2026, 3, 18, 10, 0, 0, DateTimeKind.Utc), timestamps);
    }

    [Fact]
    public void TryCreate_InvalidBase64_ReturnsFalse()
    {
        var request = new RawReadingsRequest { MeterNumber = 12345, Data = "not base64!!!" };

        var ok = _parser.TryCreate(request, out _, out var error);

        Assert.False(ok);
        Assert.Contains("Base64", error);
    }

    [Fact]
    public void TryCreate_NonPositiveMeter_ReturnsFalse()
    {
        var request = new RawReadingsRequest { MeterNumber = 0, Data = SampleData };

        var ok = _parser.TryCreate(request, out _, out var error);

        Assert.False(ok);
        Assert.Contains("meter_number", error);
    }
}
