using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;

namespace TradingCoach.Web.Services;

public sealed class ApiAuthenticationStateProvider(TradingCoachApiClient apiClient)
    : AuthenticationStateProvider
{
    private static readonly AuthenticationState Anonymous =
        new(new ClaimsPrincipal(new ClaimsIdentity()));

    public override async Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        try
        {
            var currentUser = await apiClient.GetCurrentUserAsync();
            if (currentUser is null)
            {
                return Anonymous;
            }

            var identity = new ClaimsIdentity(
                [
                    new(ClaimTypes.NameIdentifier, currentUser.Id.ToString("D")),
                    new(ClaimTypes.Name, currentUser.Email),
                    new(ClaimTypes.Email, currentUser.Email),
                ],
                authenticationType: "IdentityBearer");
            return new(new ClaimsPrincipal(identity));
        }
        catch (TradingCoachApiException)
        {
            return Anonymous;
        }
        catch (HttpRequestException)
        {
            return Anonymous;
        }
    }

    public void NotifyAuthenticationChanged() =>
        NotifyAuthenticationStateChanged(GetAuthenticationStateAsync());
}
