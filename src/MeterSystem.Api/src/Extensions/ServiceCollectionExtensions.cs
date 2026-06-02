using MeterSystem.Api.Application;
using MeterSystem.Api.Infrastructure.Messaging;
using MeterSystem.Shared.Configuration;

namespace MeterSystem.Api.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddMeterSystemApi(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<RabbitMqOptions>(configuration.GetSection(RabbitMqOptions.SectionName));

        services.AddSingleton<IReadingRequestValidator, ReadingRequestValidator>();
        services.AddSingleton<IReadingPublisher, RabbitMqReadingPublisher>();
        services.AddSingleton<IngestReadingsService>();

        return services;
    }
}
