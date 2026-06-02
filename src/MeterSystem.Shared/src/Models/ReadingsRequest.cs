using System.Text.Json.Serialization;

namespace MeterSystem.Shared.Models;

public sealed class ReadingsRequest
{
    [JsonPropertyName("meter_number")]
    public long MeterNumber { get; set; }

    [JsonPropertyName("readings")]
    public Dictionary<string, double>? Readings { get; set; }
}
