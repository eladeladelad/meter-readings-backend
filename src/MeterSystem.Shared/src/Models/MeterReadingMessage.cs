namespace MeterSystem.Shared.Models;

public sealed record MeterReadingMessage(long MeterNumber, IReadOnlyList<ReadingEntry> Readings);
