using MeterSystem.Api.Application;
using MeterSystem.Api.Extensions;
using MeterSystem.Shared.Models;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddMeterSystemApi(builder.Configuration);
builder.Services.AddHealthChecks();

var app = builder.Build();

app.MapHealthChecks("/health");

app.MapPost("/api/readings", async (ReadingsRequest? request, IngestService<ReadingsRequest> ingest, CancellationToken cancellationToken) =>
{
    var result = await ingest.IngestAsync(request, cancellationToken);
    return result.IsValid
        ? Results.Accepted()
        : Results.BadRequest(new { error = result.Error });
});

app.MapPost("/api/readings/raw", async (RawReadingsRequest? request, IngestService<RawReadingsRequest> ingest, CancellationToken cancellationToken) =>
{
    var result = await ingest.IngestAsync(request, cancellationToken);
    return result.IsValid
        ? Results.Accepted()
        : Results.BadRequest(new { error = result.Error });
});

app.Run();
