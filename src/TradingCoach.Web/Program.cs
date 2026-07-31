using Microsoft.AspNetCore.DataProtection;
using TradingCoach.Web.Components;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole();
builder.Services.AddRazorComponents();

var dataProtectionKeysPath = builder.Configuration["DataProtection:KeysPath"];
if (!string.IsNullOrWhiteSpace(dataProtectionKeysPath))
{
    var absoluteKeysPath = Path.GetFullPath(
        dataProtectionKeysPath,
        builder.Environment.ContentRootPath);
    builder.Services
        .AddDataProtection()
        .SetApplicationName("TradingCoach.Web")
        .PersistKeysToFileSystem(new DirectoryInfo(absoluteKeysPath));
}

var apiBaseUrl = builder.Configuration["Api:BaseUrl"]
    ?? throw new InvalidOperationException("Api:BaseUrl configuration is required.");
builder.Services.AddHttpClient(
    "TradingCoach.Api",
    client => client.BaseAddress = new Uri(apiBaseUrl, UriKind.Absolute));

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseAntiforgery();
app.MapStaticAssets();
app.MapRazorComponents<App>();

await app.RunAsync();
