using MeterSystem.Api.Application;
using MeterSystem.Api.Infrastructure.Messaging;
using MeterSystem.Api.Infrastructure.Parsing;
using MeterSystem.Shared.Configuration;

namespace MeterSystem.Api.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddMeterSystemApi(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<RabbitMqOptions>(configuration.GetSection(RabbitMqOptions.SectionName));

        services.AddSingleton<IReadingRequestValidator, ReadingRequestValidator>();
        services.AddSingleton<IRawReadingsParser, ProtobufRawReadingsParser>();
        services.AddSingleton<IReadingPublisher, RabbitMqReadingPublisher>();
        services.AddSingleton<IngestReadingsService>();
        services.AddSingleton<IngestRawReadingsService>();

        return services;
    }
}
