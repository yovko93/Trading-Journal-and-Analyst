using System.Text.Json;
using Microsoft.JSInterop;

namespace TradingCoach.Web.Services;

public sealed class SessionTokenStore(IJSRuntime javaScript)
{
    private const string StorageKey = "tradingcoach.auth";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<StoredTokens?> GetAsync()
    {
        try
        {
            var json = await javaScript.InvokeAsync<string?>("sessionStorage.getItem", StorageKey);
            return string.IsNullOrWhiteSpace(json)
                ? null
                : JsonSerializer.Deserialize<StoredTokens>(json, JsonOptions);
        }
        catch (JSDisconnectedException)
        {
            return null;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    public async Task SetAsync(StoredTokens tokens)
    {
        var json = JsonSerializer.Serialize(tokens, JsonOptions);
        await javaScript.InvokeVoidAsync("sessionStorage.setItem", StorageKey, json);
    }

    public ValueTask ClearAsync() =>
        javaScript.InvokeVoidAsync("sessionStorage.removeItem", StorageKey);
}

public sealed record StoredTokens(
    string AccessToken,
    string RefreshToken,
    DateTimeOffset ExpiresAt);
