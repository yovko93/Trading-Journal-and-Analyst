using System.Text.Json.Serialization;
using TradingCoach.Api.Errors;
using TradingCoach.Application;
using TradingCoach.Infrastructure;
using TradingCoach.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole();
builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddHealthChecks().AddDbContextCheck<TradingCoachDbContext>();
builder.Services.AddTradingCoachApplication();
builder.Services.AddTradingCoachInfrastructure(builder.Configuration);

var app = builder.Build();

app.UseExceptionHandler();
app.MapOpenApi();
app.MapHealthChecks("/health");
app.MapControllers();

await app.RunAsync();

public partial class Program;
