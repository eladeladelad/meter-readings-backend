using System.Data;
using Dapper;
using MeterSystem.Shared.Configuration;
using MeterSystem.Shared.Models;
using MeterSystem.Worker.Application;
using Microsoft.Extensions.Options;
using Npgsql;

namespace MeterSystem.Worker.Infrastructure.Persistence;

public sealed class PostgresMeterReadingsRepository(IOptions<PostgresOptions> options) : IMeterReadingsRepository
{
    private readonly string _connectionString = options.Value.ConnectionString;

    public async Task SaveReadingsAsync(
        long meterNumber,
        IReadOnlyList<ReadingEntry> readings,
        CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var meterId = await EnsureMeterAsync(connection, transaction, meterNumber, cancellationToken);
        await InsertReadingsAsync(connection, transaction, meterId, readings, cancellationToken);

        await transaction.CommitAsync(cancellationToken);
    }

    private static async Task<long> EnsureMeterAsync(
        IDbConnection connection,
        IDbTransaction transaction,
        long meterNumber,
        CancellationToken cancellationToken)
    {
        const string insertSql = """
            INSERT INTO meters (meter_number)
            VALUES (@MeterNumber)
            ON CONFLICT (meter_number) DO NOTHING
            """;

        await connection.ExecuteAsync(
            new CommandDefinition(insertSql, new { MeterNumber = meterNumber }, transaction, cancellationToken: cancellationToken));

        const string selectSql = "SELECT meter_id FROM meters WHERE meter_number = @MeterNumber";

        return await connection.ExecuteScalarAsync<long>(
            new CommandDefinition(selectSql, new { MeterNumber = meterNumber }, transaction, cancellationToken: cancellationToken));
    }

    private static async Task InsertReadingsAsync(
        IDbConnection connection,
        IDbTransaction transaction,
        long meterId,
        IReadOnlyList<ReadingEntry> readings,
        CancellationToken cancellationToken)
    {
        const string insertSql = """
            INSERT INTO meter_readings (meter_id, value_at, value)
            VALUES (@MeterId, @ValueAt, @Value)
            ON CONFLICT (meter_id, value_at) DO NOTHING
            """;

        var rows = readings.Select(reading => new
        {
            MeterId = meterId,
            ValueAt = reading.ValueAt,
            Value = reading.Value,
        });

        await connection.ExecuteAsync(
            new CommandDefinition(insertSql, rows, transaction, cancellationToken: cancellationToken));
    }
}
