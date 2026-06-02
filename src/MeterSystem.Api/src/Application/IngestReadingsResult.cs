namespace MeterSystem.Api.Application;

public sealed class IngestReadingsResult
{
    public bool IsValid { get; private init; }

    public string? Error { get; private init; }

    public static IngestReadingsResult Invalid(string error) =>
        new() { IsValid = false, Error = error };

    public static IngestReadingsResult Accepted() =>
        new() { IsValid = true };
}
