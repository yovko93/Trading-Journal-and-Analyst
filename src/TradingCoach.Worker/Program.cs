using TradingCoach.Infrastructure;
using TradingCoach.Worker;
using TradingCoach.Application;

var builder = Host.CreateApplicationBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole();
builder.Services.AddTradingCoachApplication();
builder.Services.AddTradingCoachInfrastructure(builder.Configuration);
builder.Services.AddHostedService<TradingCoachBackgroundWorker>();

var host = builder.Build();
await host.RunAsync();
