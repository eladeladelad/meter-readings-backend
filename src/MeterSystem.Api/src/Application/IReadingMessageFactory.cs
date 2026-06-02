using MeterSystem.Shared.Models;

namespace MeterSystem.Api.Application;

/// <summary>
/// Turns a transport-specific request (JSON, protobuf, ...) into the canonical
/// <see cref="MeterReadingMessage"/>. Adding a new input format means adding one
/// implementation of this interface — no changes to the ingest pipeline.
/// </summary>
public interface IReadingMessageFactory<TRequest>
{
    bool TryCreate(TRequest? request, out MeterReadingMessage? message, out string error);
}
