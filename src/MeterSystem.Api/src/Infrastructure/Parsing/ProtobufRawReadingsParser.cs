using Google.Protobuf;
using MeterSystem.Api.Application;
using MeterSystem.Api.Protos;
using MeterSystem.Shared.Models;

namespace MeterSystem.Api.Infrastructure.Parsing;

public sealed class ProtobufRawReadingsParser : IReadingMessageFactory<RawReadingsRequest>
{
    public bool TryCreate(RawReadingsRequest? request, out MeterReadingMessage? message, out string error)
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

        if (string.IsNullOrWhiteSpace(request.Data))
        {
            error = "data must be a non-empty Base64 string.";
            return false;
        }

        byte[] bytes;
        try
        {
            bytes = Convert.FromBase64String(request.Data);
        }
        catch (FormatException)
        {
            error = "data is not valid Base64.";
            return false;
        }

        MeterData payload;
        try
        {
            payload = MeterData.Parser.ParseFrom(bytes);
        }
        catch (InvalidProtocolBufferException)
        {
            error = "data is not a valid MeterData protobuf message.";
            return false;
        }

        if (payload.Readings.Count == 0)
        {
            error = "data must contain at least one reading.";
            return false;
        }

        var entries = new List<ReadingEntry>(payload.Readings.Count);
        foreach (var reading in payload.Readings)
        {
            if (reading.Timestamp is null)
            {
                error = "data contains a reading without a timestamp.";
                return false;
            }

            entries.Add(new ReadingEntry(reading.Timestamp.ToDateTime(), reading.Value));
        }

        message = new MeterReadingMessage(request.MeterNumber, entries);
        return true;
    }
}
