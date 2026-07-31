using TradingCoach.Infrastructure;
using TradingCoach.Worker;

var builder = Host.CreateApplicationBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole();
builder.Services.AddTradingCoachInfrastructure(builder.Configuration);
builder.Services.AddHostedService<TradingCoachBackgroundWorker>();

var host = builder.Build();
await host.RunAsync();
