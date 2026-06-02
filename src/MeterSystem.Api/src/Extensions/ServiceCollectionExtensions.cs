using MeterSystem.Api.Application;
using MeterSystem.Api.Infrastructure.Messaging;
using MeterSystem.Api.Infrastructure.Parsing;
using MeterSystem.Shared.Configuration;
using MeterSystem.Shared.Models;

namespace MeterSystem.Api.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddMeterSystemApi(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<RabbitMqOptions>(configuration.GetSection(RabbitMqOptions.SectionName));

        services.AddSingleton<IReadingMessageFactory<ReadingsRequest>, ReadingRequestValidator>();
        services.AddSingleton<IReadingMessageFactory<RawReadingsRequest>, ProtobufRawReadingsParser>();
        services.AddSingleton<IReadingPublisher, RabbitMqReadingPublisher>();
        services.AddSingleton<IngestService<ReadingsRequest>>();
        services.AddSingleton<IngestService<RawReadingsRequest>>();

        return services;
    }
}
