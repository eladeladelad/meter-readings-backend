namespace MeterSystem.Shared.Configuration;

public sealed class PostgresOptions
{
    public const string SectionName = "Postgres";

    public string ConnectionString { get; set; } =
        "Host=localhost;Port=5432;Database=meters;Username=postgres;Password=postgres";
}
