using MeterSystem.Worker.Extensions;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddMeterSystemWorker(builder.Configuration);

var host = builder.Build();
host.Run();
