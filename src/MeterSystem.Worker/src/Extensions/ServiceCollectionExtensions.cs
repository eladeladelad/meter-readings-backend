using MeterSystem.Shared.Configuration;
using MeterSystem.Worker.Application;
using MeterSystem.Worker.Infrastructure.Messaging;
using MeterSystem.Worker.Infrastructure.Persistence;

namespace MeterSystem.Worker.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddMeterSystemWorker(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<RabbitMqOptions>(configuration.GetSection(RabbitMqOptions.SectionName));
        services.Configure<PostgresOptions>(configuration.GetSection(PostgresOptions.SectionName));

        services.AddSingleton<IMeterReadingsRepository, PostgresMeterReadingsRepository>();
        services.AddSingleton<IReadingProcessor, ReadingProcessor>();
        services.AddHostedService<RabbitMqConsumerService>();

        return services;
    }
}
