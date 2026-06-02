using MeterSystem.Shared.Models;

namespace MeterSystem.Worker.Application;

public interface IReadingProcessor
{
    Task ProcessAsync(MeterReadingMessage message, CancellationToken cancellationToken);
}
