using MeterSystem.Shared.Models;

namespace MeterSystem.Api.Application;

public interface IReadingPublisher
{
    Task PublishAsync(MeterReadingMessage message, CancellationToken cancellationToken);
}
