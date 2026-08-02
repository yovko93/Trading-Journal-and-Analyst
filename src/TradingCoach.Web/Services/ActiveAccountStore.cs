using Microsoft.JSInterop;

namespace TradingCoach.Web.Services;

public sealed class ActiveAccountStore(IJSRuntime javaScript)
{
    private const string StorageKey = "tradingcoach.activeAccountId";

    public async Task<Guid?> GetAsync()
    {
        try
        {
            var value = await javaScript.InvokeAsync<string?>("sessionStorage.getItem", StorageKey);
            return Guid.TryParse(value, out var id) ? id : null;
        }
        catch (JSDisconnectedException)
        {
            return null;
        }
    }

    public ValueTask SetAsync(Guid accountId) =>
        javaScript.InvokeVoidAsync("sessionStorage.setItem", StorageKey, accountId.ToString("D"));
}
