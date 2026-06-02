using MeterSystem.Shared.Models;

namespace MeterSystem.Api.Application;

public interface IReadingRequestValidator
{
    bool TryValidate(ReadingsRequest? request, out MeterReadingMessage? message, out string error);
}
