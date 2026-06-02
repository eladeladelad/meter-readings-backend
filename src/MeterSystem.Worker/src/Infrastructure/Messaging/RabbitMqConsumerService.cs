using System.Text;
using System.Text.Json;
using MeterSystem.Shared.Configuration;
using MeterSystem.Shared.Models;
using MeterSystem.Worker.Application;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace MeterSystem.Worker.Infrastructure.Messaging;

public sealed class RabbitMqConsumerService(
    IServiceProvider serviceProvider,
    IOptions<RabbitMqOptions> options,
    ILogger<RabbitMqConsumerService> logger) : BackgroundService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunConsumerAsync(settings, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "RabbitMQ consumer failed; retrying in 5 seconds");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }

    private async Task RunConsumerAsync(RabbitMqOptions settings, CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = settings.Host,
            Port = settings.Port,
            UserName = settings.UserName,
            Password = settings.Password,
        };

        await using var connection = await factory.CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await channel.QueueDeclareAsync(
            queue: settings.QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            cancellationToken: stoppingToken);

        await channel.QueueDeclareAsync(
            queue: settings.DeadLetterQueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            cancellationToken: stoppingToken);

        await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false, cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += (_, eventArgs) =>
            HandleMessageAsync(eventArgs, channel, settings, stoppingToken);

        await channel.BasicConsumeAsync(
            queue: settings.QueueName,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        logger.LogInformation("RabbitMQ consumer listening on queue {QueueName}", settings.QueueName);

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task HandleMessageAsync(
        BasicDeliverEventArgs eventArgs,
        IChannel channel,
        RabbitMqOptions settings,
        CancellationToken stoppingToken)
    {
        try
        {
            var json = Encoding.UTF8.GetString(eventArgs.Body.Span);
            var message = JsonSerializer.Deserialize<MeterReadingMessage>(json, JsonOptions)
                ?? throw new InvalidOperationException("Message body deserialized to null.");

            await using var scope = serviceProvider.CreateAsyncScope();
            var processor = scope.ServiceProvider.GetRequiredService<IReadingProcessor>();
            await processor.ProcessAsync(message, stoppingToken);

            await channel.BasicAckAsync(eventArgs.DeliveryTag, multiple: false, stoppingToken);
        }
        catch (Exception ex)
        {
            var retryCount = GetRetryCount(eventArgs.BasicProperties);
            if (retryCount >= settings.MaxRetryCount)
            {
                logger.LogError(
                    ex,
                    "Message processing failed after {RetryCount} attempts; moving to dead-letter queue {DeadLetterQueue}",
                    retryCount,
                    settings.DeadLetterQueueName);

                var deadLetterProperties = new BasicProperties
                {
                    Persistent = true,
                    Headers = new Dictionary<string, object?>
                    {
                        ["x-original-queue"] = settings.QueueName,
                        ["x-retry-count"] = retryCount,
                        ["x-error"] = ex.Message,
                    },
                };

                await channel.BasicPublishAsync(
                    exchange: string.Empty,
                    routingKey: settings.DeadLetterQueueName,
                    mandatory: false,
                    basicProperties: deadLetterProperties,
                    body: eventArgs.Body,
                    cancellationToken: stoppingToken);

                await channel.BasicAckAsync(eventArgs.DeliveryTag, multiple: false, stoppingToken);
                return;
            }

            logger.LogWarning(
                ex,
                "Failed to process message attempt {RetryAttempt}/{MaxRetryCount}; requeueing",
                retryCount + 1,
                settings.MaxRetryCount);

            var retryHeaders = eventArgs.BasicProperties?.Headers is null
                ? new Dictionary<string, object?>()
                : new Dictionary<string, object?>(eventArgs.BasicProperties.Headers);
            retryHeaders["x-retry-count"] = retryCount + 1;

            var retryProperties = new BasicProperties
            {
                Persistent = true,
                Headers = retryHeaders,
            };

            await channel.BasicPublishAsync(
                exchange: string.Empty,
                routingKey: settings.QueueName,
                mandatory: false,
                basicProperties: retryProperties,
                body: eventArgs.Body,
                cancellationToken: stoppingToken);

            await channel.BasicAckAsync(eventArgs.DeliveryTag, multiple: false, stoppingToken);
        }
    }

    private static int GetRetryCount(IReadOnlyBasicProperties? properties)
    {
        if (properties?.Headers is null)
        {
            return 0;
        }

        if (!properties.Headers.TryGetValue("x-retry-count", out var value) || value is null)
        {
            return 0;
        }

        return value switch
        {
            int i => i,
            long l => (int)l,
            byte b => b,
            byte[] bytes when int.TryParse(Encoding.UTF8.GetString(bytes), out var parsed) => parsed,
            _ => 0,
        };
    }
}
