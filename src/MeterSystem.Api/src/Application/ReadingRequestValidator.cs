using System.Globalization;
using MeterSystem.Shared.Models;

namespace MeterSystem.Api.Application;

public sealed class ReadingRequestValidator : IReadingMessageFactory<ReadingsRequest>
{
    public bool TryCreate(ReadingsRequest? request, out MeterReadingMessage? message, out string error)
    {
        message = null;
        error = string.Empty;

        if (request is null)
        {
            error = "Request body is required.";
            return false;
        }

        if (request.MeterNumber <= 0)
        {
            error = "meter_number must be a positive integer.";
            return false;
        }

        if (request.Readings is null || request.Readings.Count == 0)
        {
            error = "readings must contain at least one entry.";
            return false;
        }

        var entries = new List<ReadingEntry>(request.Readings.Count);

        foreach (var (timestamp, value) in request.Readings)
        {
            if (string.IsNullOrWhiteSpace(timestamp))
            {
                error = "readings contains an empty timestamp key.";
                return false;
            }

            if (!DateTime.TryParse(
                    timestamp,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind,
                    out var valueAt))
            {
                error = $"readings contains an invalid timestamp: '{timestamp}'.";
                return false;
            }

            if (valueAt.Kind == DateTimeKind.Unspecified)
            {
                valueAt = DateTime.SpecifyKind(valueAt, DateTimeKind.Utc);
            }

            entries.Add(new ReadingEntry(valueAt.ToUniversalTime(), value));
        }

        message = new MeterReadingMessage(request.MeterNumber, entries);
        return true;
    }
}
