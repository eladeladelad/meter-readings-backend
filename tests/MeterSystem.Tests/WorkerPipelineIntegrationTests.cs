using System.Text;
using System.Text.Json;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using MeterSystem.Shared.Models;
using MeterSystem.Worker.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Npgsql;
using RabbitMQ.Client;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;
using Xunit;

namespace MeterSystem.Tests;

public sealed class WorkerPipelineIntegrationTests
{
    private const string QueueName = "meter.readings.integration";
    private const string DeadLetterQueueName = "meter.readings.integration.dlq";
    private const string SchemaSql = """
        CREATE TABLE IF NOT EXISTS meters (
            meter_id BIGINT GENERATED ALWAYS AS IDENTITY NOT NULL PRIMARY KEY,
            meter_number BIGINT NOT NULL UNIQUE
        );

        CREATE TABLE IF NOT EXISTS meter_readings (
            meter_id BIGINT NOT NULL REFERENCES meters(meter_id),
            value_at TIMESTAMPTZ NOT NULL,
            value NUMERIC NOT NULL,
            received_at_utc TIMESTAMPTZ NOT NULL DEFAULT NOW(),
            PRIMARY KEY (meter_id, value_at)
        );
        """;

    [Fact]
    public async Task Worker_ConsumesQueueMessage_AndPersistsIdempotently()
    {
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMinutes(2));

        await using var postgres = new PostgreSqlBuilder()
            .WithImage("postgres:18")
            .WithDatabase("meters")
            .WithUsername("postgres")
            .WithPassword("postgres")
            .Build();

        await using var rabbit = new RabbitMqBuilder()
            .WithImage("rabbitmq:3-management")
            .Build();

        await postgres.StartAsync(cancellation.Token);
        await rabbit.StartAsync(cancellation.Token);
        var rabbitConnectionString = rabbit.GetConnectionString();
        await WaitForRabbitAsync(rabbitConnectionString, cancellation.Token);

        await InitializeSchemaAsync(postgres.GetConnectionString(), cancellation.Token);

        using var host = BuildWorkerHost(postgres.GetConnectionString(), rabbitConnectionString);
        await host.StartAsync(cancellation.Token);

        var message = new MeterReadingMessage(
            MeterNumber: 99999,
            Readings:
            [
                new ReadingEntry(new DateTime(2026, 03, 18, 10, 15, 00, DateTimeKind.Utc), 1234.56),
                new ReadingEntry(new DateTime(2026, 03, 18, 10, 00, 00, DateTimeKind.Utc), 1234.51),
            ]);

        await PublishAsync(rabbitConnectionString, message, cancellation.Token);
        await PublishAsync(rabbitConnectionString, message, cancellation.Token);

        var count = await WaitForCountAsync(postgres.GetConnectionString(), expected: 2, cancellation.Token);
        Assert.Equal(2, count);

        await host.StopAsync(cancellation.Token);
    }

    [Fact]
    public async Task Worker_InvalidPayload_IsDeadLetteredAfterRetryLimit()
    {
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMinutes(2));

        await using var postgres = new PostgreSqlBuilder()
            .WithImage("postgres:18")
            .WithDatabase("meters")
            .WithUsername("postgres")
            .WithPassword("postgres")
            .Build();

        await using var rabbit = new RabbitMqBuilder()
            .WithImage("rabbitmq:3-management")
            .Build();

        await postgres.StartAsync(cancellation.Token);
        await rabbit.StartAsync(cancellation.Token);
        var rabbitConnectionString = rabbit.GetConnectionString();
        await WaitForRabbitAsync(rabbitConnectionString, cancellation.Token);

        await InitializeSchemaAsync(postgres.GetConnectionString(), cancellation.Token);

        using var host = BuildWorkerHost(postgres.GetConnectionString(), rabbitConnectionString, maxRetryCount: 2);
        await host.StartAsync(cancellation.Token);

        await PublishRawAsync(rabbitConnectionString, "not-valid-json"u8.ToArray(), cancellation.Token);

        var dlqCount = await WaitForQueueCountAsync(rabbitConnectionString, DeadLetterQueueName, expected: 1, cancellation.Token);
        Assert.Equal(1, dlqCount);

        await host.StopAsync(cancellation.Token);
    }

    private static IHost BuildWorkerHost(string postgresConnectionString, string rabbitConnectionString, int maxRetryCount = 3)
    {
        var amqp = new Uri(rabbitConnectionString);
        var userInfo = amqp.UserInfo.Split(':', 2);
        var userName = userInfo.Length > 0 ? Uri.UnescapeDataString(userInfo[0]) : "guest";
        var password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : "guest";

        var settings = new Dictionary<string, string?>
        {
            ["RabbitMq:Host"] = amqp.Host,
            ["RabbitMq:Port"] = amqp.Port.ToString(),
            ["RabbitMq:UserName"] = userName,
            ["RabbitMq:Password"] = password,
            ["RabbitMq:QueueName"] = QueueName,
            ["RabbitMq:DeadLetterQueueName"] = DeadLetterQueueName,
            ["RabbitMq:MaxRetryCount"] = maxRetryCount.ToString(),
            ["Postgres:ConnectionString"] = postgresConnectionString,
        };

        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(settings);
        builder.Services.AddMeterSystemWorker(builder.Configuration);
        return builder.Build();
    }

    private static async Task InitializeSchemaAsync(string connectionString, CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(SchemaSql, connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task PublishAsync(string rabbitConnectionString, MeterReadingMessage message, CancellationToken cancellationToken)
    {
        var amqp = new Uri(rabbitConnectionString);
        var userInfo = amqp.UserInfo.Split(':', 2);
        var userName = userInfo.Length > 0 ? Uri.UnescapeDataString(userInfo[0]) : "guest";
        var password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : "guest";

        var factory = new ConnectionFactory
        {
            HostName = amqp.Host,
            Port = amqp.Port,
            UserName = userName,
            Password = password,
        };

        await using var connection = await factory.CreateConnectionAsync(cancellationToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);
        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            cancellationToken: cancellationToken);

        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message));
        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: QueueName,
            mandatory: false,
            basicProperties: new BasicProperties { Persistent = true },
            body: body,
            cancellationToken: cancellationToken);
    }

    private static async Task PublishRawAsync(string rabbitConnectionString, byte[] body, CancellationToken cancellationToken)
    {
        var amqp = new Uri(rabbitConnectionString);
        var userInfo = amqp.UserInfo.Split(':', 2);
        var userName = userInfo.Length > 0 ? Uri.UnescapeDataString(userInfo[0]) : "guest";
        var password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : "guest";

        var factory = new ConnectionFactory
        {
            HostName = amqp.Host,
            Port = amqp.Port,
            UserName = userName,
            Password = password,
        };

        await using var connection = await factory.CreateConnectionAsync(cancellationToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);
        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            cancellationToken: cancellationToken);

        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: QueueName,
            mandatory: false,
            basicProperties: new BasicProperties { Persistent = true },
            body: body,
            cancellationToken: cancellationToken);
    }

    private static async Task WaitForRabbitAsync(string rabbitConnectionString, CancellationToken cancellationToken)
    {
        var amqp = new Uri(rabbitConnectionString);
        var userInfo = amqp.UserInfo.Split(':', 2);
        var userName = userInfo.Length > 0 ? Uri.UnescapeDataString(userInfo[0]) : "guest";
        var password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : "guest";

        var timeoutAt = DateTime.UtcNow.AddSeconds(30);
        while (DateTime.UtcNow < timeoutAt)
        {
            try
            {
                var factory = new ConnectionFactory
                {
                    HostName = amqp.Host,
                    Port = amqp.Port,
                    UserName = userName,
                    Password = password,
                };
                await using var connection = await factory.CreateConnectionAsync(cancellationToken);
                return;
            }
            catch
            {
                await Task.Delay(500, cancellationToken);
            }
        }

        throw new TimeoutException("RabbitMQ container did not become reachable in time.");
    }

    private static async Task<int> WaitForCountAsync(string connectionString, int expected, CancellationToken cancellationToken)
    {
        var timeoutAt = DateTime.UtcNow.AddSeconds(30);
        while (DateTime.UtcNow < timeoutAt)
        {
            var count = await ReadCountAsync(connectionString, cancellationToken);
            if (count == expected)
            {
                return count;
            }

            await Task.Delay(500, cancellationToken);
        }

        return await ReadCountAsync(connectionString, cancellationToken);
    }

    private static async Task<int> WaitForQueueCountAsync(
        string rabbitConnectionString,
        string queueName,
        int expected,
        CancellationToken cancellationToken)
    {
        var timeoutAt = DateTime.UtcNow.AddSeconds(30);
        while (DateTime.UtcNow < timeoutAt)
        {
            var count = await ReadQueueCountAsync(rabbitConnectionString, queueName, cancellationToken);
            if (count >= expected)
            {
                return count;
            }

            await Task.Delay(500, cancellationToken);
        }

        return await ReadQueueCountAsync(rabbitConnectionString, queueName, cancellationToken);
    }

    private static async Task<int> ReadQueueCountAsync(
        string rabbitConnectionString,
        string queueName,
        CancellationToken cancellationToken)
    {
        var amqp = new Uri(rabbitConnectionString);
        var userInfo = amqp.UserInfo.Split(':', 2);
        var userName = userInfo.Length > 0 ? Uri.UnescapeDataString(userInfo[0]) : "guest";
        var password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : "guest";

        var factory = new ConnectionFactory
        {
            HostName = amqp.Host,
            Port = amqp.Port,
            UserName = userName,
            Password = password,
        };

        await using var connection = await factory.CreateConnectionAsync(cancellationToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);
        var result = await channel.QueueDeclarePassiveAsync(queueName, cancellationToken);
        return Convert.ToInt32(result.MessageCount);
    }

    private static async Task<int> ReadCountAsync(string connectionString, CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(
            """
            SELECT COUNT(*)
            FROM meter_readings r
            JOIN meters m ON m.meter_id = r.meter_id
            WHERE m.meter_number = 99999
            """,
            connection);
        var scalar = await command.ExecuteScalarAsync(cancellationToken);
        return Convert.ToInt32(scalar);
    }
}
