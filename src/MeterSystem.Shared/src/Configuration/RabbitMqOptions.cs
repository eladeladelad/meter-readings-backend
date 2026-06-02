namespace MeterSystem.Shared.Configuration;

public sealed class RabbitMqOptions
{
    public const string SectionName = "RabbitMq";

    public string Host { get; set; } = "localhost";

    public int Port { get; set; } = 5672;

    public string UserName { get; set; } = "guest";

    public string Password { get; set; } = "guest";

    public string QueueName { get; set; } = "meter.readings";

    public string DeadLetterQueueName { get; set; } = "meter.readings.dlq";

    public int MaxRetryCount { get; set; } = 3;
}
