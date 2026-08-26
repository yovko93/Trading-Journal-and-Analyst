using System.Text.Json.Serialization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using TradingCoach.Api.Errors;
using TradingCoach.Api.Identity;
using TradingCoach.Api.Health;
using TradingCoach.Application;
using TradingCoach.Application.Abstractions;
using TradingCoach.Infrastructure;
using TradingCoach.Infrastructure.Identity;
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
builder.Services.AddHealthChecks()
    .AddDbContextCheck<TradingCoachDbContext>()
    .AddCheck<OperationalConfigurationHealthCheck>("operational_configuration");
builder.Services.AddTradingCoachApplication();
builder.Services.AddTradingCoachInfrastructure(builder.Configuration);
var dataProtectionKeysPath = builder.Configuration["DataProtection:KeysPath"];
if (!string.IsNullOrWhiteSpace(dataProtectionKeysPath))
{
    var absoluteKeysPath = Path.GetFullPath(dataProtectionKeysPath, builder.Environment.ContentRootPath);
    Directory.CreateDirectory(absoluteKeysPath);
    builder.Services
        .AddDataProtection()
        .SetApplicationName("TradingCoach.Api")
        .PersistKeysToFileSystem(new DirectoryInfo(absoluteKeysPath));
}
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();
builder.Services.AddAuthorization();
builder.Services
    .AddIdentityApiEndpoints<ApplicationUser>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 10;
        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireNonAlphanumeric = true;
        options.Lockout.AllowedForNewUsers = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    })
    .AddRoles<IdentityRole<Guid>>()
    .AddEntityFrameworkStores<TradingCoachDbContext>();

var app = builder.Build();

app.UseExceptionHandler();
app.UseAuthentication();
app.UseAuthorization();
app.MapOpenApi();
app.MapHealthChecks("/health");
app.MapGroup("/api/auth").MapIdentityApi<ApplicationUser>();
app.MapControllers();

await app.RunAsync();

public partial class Program;
