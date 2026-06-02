using MeterSystem.Shared.Models;

namespace MeterSystem.Api.Application;

public interface IRawReadingsParser
{
    bool TryParse(RawReadingsRequest? request, out MeterReadingMessage? message, out string error);
}
