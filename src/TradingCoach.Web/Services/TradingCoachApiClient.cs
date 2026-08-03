using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using TradingCoach.Contracts.Authentication;
using TradingCoach.Contracts.Enums;
using TradingCoach.Contracts.Importing;
using TradingCoach.Contracts.Trades;
using TradingCoach.Contracts.TradingAccounts;
using TradingCoach.Contracts.WeeklyReviews;

namespace TradingCoach.Web.Services;

public sealed class TradingCoachApiClient(
    IHttpClientFactory httpClientFactory,
    SessionTokenStore tokenStore)
{
    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();

    public async Task RegisterAsync(string email, string password, CancellationToken cancellationToken = default)
    {
        using var response = await Client.PostAsJsonAsync(
            "/api/auth/register",
            new IdentityRegisterRequest(email, password),
            JsonOptions,
            cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    public async Task LoginAsync(string email, string password, CancellationToken cancellationToken = default)
    {
        using var response = await Client.PostAsJsonAsync(
            "/api/auth/login?useCookies=false&useSessionCookies=false",
            new IdentityLoginRequest(email, password),
            JsonOptions,
            cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        var token = await response.Content.ReadFromJsonAsync<IdentityAccessTokenResponse>(
            JsonOptions,
            cancellationToken) ?? throw new TradingCoachApiException(500, "The API returned an empty login response.");
        await tokenStore.SetAsync(new(
            token.AccessToken,
            token.RefreshToken,
            DateTimeOffset.UtcNow.AddSeconds(token.ExpiresIn)));
    }

    public async Task LogoutAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await SendAuthorizedAsync(
                () => new(HttpMethod.Post, "/api/auth/logout"),
                retryAfterRefresh: false,
                cancellationToken);
            if (response.StatusCode != HttpStatusCode.Unauthorized)
            {
                await EnsureSuccessAsync(response, cancellationToken);
            }
        }
        finally
        {
            await tokenStore.ClearAsync();
        }
    }

    public async Task<CurrentUserResponse?> GetCurrentUserAsync(CancellationToken cancellationToken = default)
    {
        using var response = await SendAuthorizedAsync(
            () => new(HttpMethod.Get, "/api/auth/me"),
            retryAfterRefresh: true,
            cancellationToken);
        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            await tokenStore.ClearAsync();
            return null;
        }

        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<CurrentUserResponse>(JsonOptions, cancellationToken);
    }

    public Task<IReadOnlyList<TradingAccountResponse>> GetAccountsAsync(
        CancellationToken cancellationToken = default) =>
        GetAuthorizedAsync<IReadOnlyList<TradingAccountResponse>>(
            "/api/trading-accounts",
            cancellationToken);

    public Task<TradingAccountResponse> CreateAccountAsync(
        CreateTradingAccountRequest request,
        CancellationToken cancellationToken = default) =>
        PostAuthorizedAsync<CreateTradingAccountRequest, TradingAccountResponse>(
            "/api/trading-accounts",
            request,
            cancellationToken);

    public async Task<TradeImportResponse> ImportBrokerCsvAsync(
        Guid accountId,
        ImportSource source,
        string fileName,
        Stream stream,
        string sourceTimeZoneId,
        CancellationToken cancellationToken = default)
    {
        var sourceRoute = source switch
        {
            ImportSource.TradovateCsv => "tradovate",
            ImportSource.TopstepCsv => "topstep",
            _ => throw new ArgumentOutOfRangeException(nameof(source), source, "Unsupported broker CSV source."),
        };
        using var response = await SendAuthorizedAsync(
            () =>
            {
                if (stream.CanSeek)
                {
                    stream.Position = 0;
                }

                var content = new MultipartFormDataContent();
                var fileContent = new StreamContent(stream);
                fileContent.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
                content.Add(fileContent, "file", Path.GetFileName(fileName));
                content.Add(new StringContent(sourceTimeZoneId), "sourceTimeZoneId");
                return new(HttpMethod.Post, $"/api/trading-accounts/{accountId:D}/imports/{sourceRoute}")
                {
                    Content = content,
                };
            },
            retryAfterRefresh: true,
            cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await ReadRequiredAsync<TradeImportResponse>(response, cancellationToken);
    }

    public Task<IReadOnlyList<ImportBatchResponse>> GetImportsAsync(
        Guid accountId,
        CancellationToken cancellationToken = default) =>
        GetAuthorizedAsync<IReadOnlyList<ImportBatchResponse>>(
            $"/api/trading-accounts/{accountId:D}/imports",
            cancellationToken);

    public Task<PagedResponse<ImportRowResponse>> GetImportRowsAsync(
        Guid accountId,
        Guid importBatchId,
        int page,
        int pageSize,
        ImportedExecutionStatus? status,
        CancellationToken cancellationToken = default)
    {
        var statusQuery = status is null ? string.Empty : $"&status={status}";
        return GetAuthorizedAsync<PagedResponse<ImportRowResponse>>(
            $"/api/trading-accounts/{accountId:D}/imports/{importBatchId:D}/rows?page={page}&pageSize={pageSize}{statusQuery}",
            cancellationToken);
    }

    public Task<PagedResponse<TradeResponse>> GetTradesAsync(
        Guid? accountId,
        string? instrument,
        TradeStatus? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = new List<string> { $"page={page}", $"pageSize={pageSize}" };
        if (accountId is not null)
        {
            query.Add($"tradingAccountId={accountId:D}");
        }

        if (!string.IsNullOrWhiteSpace(instrument))
        {
            query.Add($"instrument={Uri.EscapeDataString(instrument.Trim())}");
        }

        if (status is not null)
        {
            query.Add($"status={status}");
        }

        return GetAuthorizedAsync<PagedResponse<TradeResponse>>(
            $"/api/trades?{string.Join('&', query)}",
            cancellationToken);
    }

    public Task<TradeResponse> GetTradeAsync(Guid tradeId, CancellationToken cancellationToken = default) =>
        GetAuthorizedAsync<TradeResponse>($"/api/trades/{tradeId:D}", cancellationToken);

    public Task<WeeklyReviewGenerationResponse> GenerateWeeklyReviewAsync(
        Guid accountId,
        GenerateWeeklyReviewRequest request,
        CancellationToken cancellationToken = default) =>
        PostAuthorizedAsync<GenerateWeeklyReviewRequest, WeeklyReviewGenerationResponse>(
            $"/api/trading-accounts/{accountId:D}/weekly-reviews",
            request,
            cancellationToken);

    public Task<PagedResponse<WeeklyReviewSummaryResponse>> GetWeeklyReviewsAsync(
        Guid accountId,
        int page = 1,
        int pageSize = 25,
        CancellationToken cancellationToken = default) =>
        GetAuthorizedAsync<PagedResponse<WeeklyReviewSummaryResponse>>(
            $"/api/trading-accounts/{accountId:D}/weekly-reviews?page={page}&pageSize={pageSize}",
            cancellationToken);

    public Task<WeeklyReviewDetailsResponse> GetWeeklyReviewAsync(
        Guid accountId,
        Guid reviewId,
        CancellationToken cancellationToken = default) =>
        GetAuthorizedAsync<WeeklyReviewDetailsResponse>(
            $"/api/trading-accounts/{accountId:D}/weekly-reviews/{reviewId:D}",
            cancellationToken);

    private HttpClient Client => httpClientFactory.CreateClient("TradingCoach.Api");

    private async Task<T> GetAuthorizedAsync<T>(string path, CancellationToken cancellationToken)
    {
        using var response = await SendAuthorizedAsync(
            () => new(HttpMethod.Get, path),
            retryAfterRefresh: true,
            cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await ReadRequiredAsync<T>(response, cancellationToken);
    }

    private async Task<TResponse> PostAuthorizedAsync<TRequest, TResponse>(
        string path,
        TRequest body,
        CancellationToken cancellationToken)
    {
        using var response = await SendAuthorizedAsync(
            () => new(HttpMethod.Post, path)
            {
                Content = JsonContent.Create(body, options: JsonOptions),
            },
            retryAfterRefresh: true,
            cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await ReadRequiredAsync<TResponse>(response, cancellationToken);
    }

    private async Task<HttpResponseMessage> SendAuthorizedAsync(
        Func<HttpRequestMessage> requestFactory,
        bool retryAfterRefresh,
        CancellationToken cancellationToken)
    {
        var tokens = await tokenStore.GetAsync();
        using var request = requestFactory();
        if (tokens is not null)
        {
            request.Headers.Authorization = new("Bearer", tokens.AccessToken);
        }

        var response = await Client.SendAsync(request, cancellationToken);
        if (response.StatusCode != HttpStatusCode.Unauthorized || !retryAfterRefresh || tokens is null)
        {
            return response;
        }

        response.Dispose();
        var refreshed = await RefreshAsync(tokens.RefreshToken, cancellationToken);
        if (!refreshed)
        {
            return new(HttpStatusCode.Unauthorized);
        }

        tokens = await tokenStore.GetAsync();
        using var retryRequest = requestFactory();
        retryRequest.Headers.Authorization = new("Bearer", tokens!.AccessToken);
        return await Client.SendAsync(retryRequest, cancellationToken);
    }

    private async Task<bool> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
    {
        using var response = await Client.PostAsJsonAsync(
            "/api/auth/refresh",
            new IdentityRefreshRequest(refreshToken),
            JsonOptions,
            cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            await tokenStore.ClearAsync();
            return false;
        }

        var token = await response.Content.ReadFromJsonAsync<IdentityAccessTokenResponse>(
            JsonOptions,
            cancellationToken);
        if (token is null)
        {
            await tokenStore.ClearAsync();
            return false;
        }

        await tokenStore.SetAsync(new(
            token.AccessToken,
            token.RefreshToken,
            DateTimeOffset.UtcNow.AddSeconds(token.ExpiresIn)));
        return true;
    }

    private static async Task<T> ReadRequiredAsync<T>(
        HttpResponseMessage response,
        CancellationToken cancellationToken) =>
        await response.Content.ReadFromJsonAsync<T>(JsonOptions, cancellationToken)
        ?? throw new TradingCoachApiException(500, "The API returned an empty response.");

    private static async Task EnsureSuccessAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var message = $"The API request failed with status {(int)response.StatusCode}.";
        Guid? existingBatchId = null;
        try
        {
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            if (document.RootElement.TryGetProperty("detail", out var detail))
            {
                message = detail.GetString() ?? message;
            }
            else if (document.RootElement.TryGetProperty("title", out var title))
            {
                message = title.GetString() ?? message;
            }

            if (document.RootElement.TryGetProperty("existingImportBatchId", out var batchId)
                && batchId.TryGetGuid(out var parsedBatchId))
            {
                existingBatchId = parsedBatchId;
            }
        }
        catch (JsonException)
        {
            // A non-Problem-Details response still receives a safe generic message.
        }

        throw new TradingCoachApiException((int)response.StatusCode, message, existingBatchId);
    }

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }
}
