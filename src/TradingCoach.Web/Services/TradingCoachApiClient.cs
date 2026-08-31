using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using TradingCoach.Contracts.Authentication;
using TradingCoach.Contracts.Automation;
using TradingCoach.Contracts.Enums;
using TradingCoach.Contracts.Importing;
using TradingCoach.Contracts.Notifications;
using TradingCoach.Contracts.MarketData;
using TradingCoach.Contracts.Ict;
using TradingCoach.Contracts.MarketAnalysis;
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
        Guid? tradingSetupId = null,
        TradingSession? session = null,
        TradeReviewStatus? reviewStatus = null,
        bool? followedTradingPlan = null,
        Guid? tradingMistakeId = null,
        Guid? tagId = null,
        DateTimeOffset? from = null,
        DateTimeOffset? to = null,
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
        if (tradingSetupId is not null) query.Add($"tradingSetupId={tradingSetupId:D}");
        if (session is not null) query.Add($"session={session}");
        if (reviewStatus is not null) query.Add($"reviewStatus={reviewStatus}");
        if (followedTradingPlan is not null) query.Add($"followedTradingPlan={followedTradingPlan.ToString()!.ToLowerInvariant()}");
        if (tradingMistakeId is not null) query.Add($"tradingMistakeId={tradingMistakeId:D}");
        if (tagId is not null) query.Add($"tagId={tagId:D}");
        if (from is not null) query.Add($"from={Uri.EscapeDataString(from.Value.ToString("O"))}");
        if (to is not null) query.Add($"to={Uri.EscapeDataString(to.Value.ToString("O"))}");

        return GetAuthorizedAsync<PagedResponse<TradeResponse>>(
            $"/api/trades?{string.Join('&', query)}",
            cancellationToken);
    }

    public Task<TradeResponse> GetTradeAsync(Guid tradeId, CancellationToken cancellationToken = default) =>
        GetAuthorizedAsync<TradeResponse>($"/api/trades/{tradeId:D}", cancellationToken);

    public Task<TradeClassificationResponse> GetTradeClassificationAsync(Guid tradeId, CancellationToken token = default) =>
        GetAuthorizedAsync<TradeClassificationResponse>($"/api/trades/{tradeId:D}/classification", token);

    public Task<TradeClassificationResponse> UpdateTradeClassificationAsync(Guid tradeId,
        UpdateTradeClassificationRequest request, CancellationToken token = default) =>
        PutAuthorizedAsync<UpdateTradeClassificationRequest, TradeClassificationResponse>(
            $"/api/trades/{tradeId:D}/classification", request, token);

    public Task<TradeClassificationResponse> FreezeTradeAsync(Guid tradeId, FreezeTradeRequest request,
        CancellationToken token = default) => PostAuthorizedAsync<FreezeTradeRequest, TradeClassificationResponse>(
            $"/api/trades/{tradeId:D}/freeze", request, token);

    public Task<TradeClassificationResponse> UnfreezeTradeAsync(Guid tradeId, UnfreezeTradeRequest request,
        CancellationToken token = default) => PostAuthorizedAsync<UnfreezeTradeRequest, TradeClassificationResponse>(
            $"/api/trades/{tradeId:D}/unfreeze", request, token);

    public Task<IReadOnlyList<TradeAuditEntryResponse>> GetTradeAuditAsync(Guid tradeId,
        CancellationToken token = default) => GetAuthorizedAsync<IReadOnlyList<TradeAuditEntryResponse>>(
            $"/api/trades/{tradeId:D}/audit?pageSize=100", token);

    public Task<TradeJournalEntryResponse> AddTradeJournalEntryAsync(Guid tradeId,
        AddTradeJournalEntryRequest request, CancellationToken token = default) =>
        PostAuthorizedAsync<AddTradeJournalEntryRequest, TradeJournalEntryResponse>(
            $"/api/trades/{tradeId:D}/journal-entries", request, token);
    public Task<TradeJournalEntryResponse> UpdateTradeJournalEntryAsync(Guid tradeId, Guid entryId,
        UpdateTradeJournalEntryRequest request, CancellationToken token = default) =>
        PutAuthorizedAsync<UpdateTradeJournalEntryRequest, TradeJournalEntryResponse>(
            $"/api/trades/{tradeId:D}/journal-entries/{entryId:D}", request, token);
    public async Task DeleteTradeJournalEntryAsync(Guid tradeId, Guid entryId,
        DeleteTradeJournalEntryRequest request, CancellationToken token = default)
    {
        using var response = await SendAuthorizedAsync(() => new(HttpMethod.Delete,
            $"/api/trades/{tradeId:D}/journal-entries/{entryId:D}")
        { Content = JsonContent.Create(request, options: JsonOptions) }, true, token);
        await EnsureSuccessAsync(response, token);
    }
    public Task<TradeClassificationResponse> CorrectTradeAsync(Guid tradeId,
        CorrectTradeMetadataRequest request, CancellationToken token = default) =>
        PostAuthorizedAsync<CorrectTradeMetadataRequest, TradeClassificationResponse>(
            $"/api/trades/{tradeId:D}/corrections", request, token);

    public Task<IReadOnlyList<TradingSetupResponse>> GetTradingSetupsAsync(bool includeArchived = false,
        CancellationToken token = default) => GetAuthorizedAsync<IReadOnlyList<TradingSetupResponse>>(
            $"/api/trading-setups?includeArchived={includeArchived.ToString().ToLowerInvariant()}", token);
    public Task<TradingSetupResponse> CreateTradingSetupAsync(SaveTradingSetupRequest request, CancellationToken token = default) =>
        PostAuthorizedAsync<SaveTradingSetupRequest, TradingSetupResponse>("/api/trading-setups", request, token);
    public Task<TradingSetupResponse> UpdateTradingSetupAsync(Guid id, SaveTradingSetupRequest request, CancellationToken token = default) =>
        PutAuthorizedAsync<SaveTradingSetupRequest, TradingSetupResponse>($"/api/trading-setups/{id:D}", request, token);
    public Task<TradingSetupResponse> SetTradingSetupArchivedAsync(Guid id, bool archived, CancellationToken token = default) =>
        PostAuthorizedAsync<object, TradingSetupResponse>($"/api/trading-setups/{id:D}/{(archived ? "archive" : "reactivate")}", new { }, token);

    public Task<IReadOnlyList<TradingMistakeResponse>> GetTradingMistakesAsync(bool includeArchived = false,
        CancellationToken token = default) => GetAuthorizedAsync<IReadOnlyList<TradingMistakeResponse>>(
            $"/api/trading-mistakes?includeArchived={includeArchived.ToString().ToLowerInvariant()}", token);
    public Task<TradingMistakeResponse> CreateTradingMistakeAsync(SaveTradingMistakeRequest request, CancellationToken token = default) =>
        PostAuthorizedAsync<SaveTradingMistakeRequest, TradingMistakeResponse>("/api/trading-mistakes", request, token);
    public Task<TradingMistakeResponse> UpdateTradingMistakeAsync(Guid id, SaveTradingMistakeRequest request, CancellationToken token = default) =>
        PutAuthorizedAsync<SaveTradingMistakeRequest, TradingMistakeResponse>($"/api/trading-mistakes/{id:D}", request, token);
    public Task<TradingMistakeResponse> SetTradingMistakeArchivedAsync(Guid id, bool archived, CancellationToken token = default) =>
        PostAuthorizedAsync<object, TradingMistakeResponse>($"/api/trading-mistakes/{id:D}/{(archived ? "archive" : "reactivate")}", new { }, token);

    public Task<IReadOnlyList<TradeTagResponse>> GetTagsAsync(bool includeArchived = false,
        CancellationToken token = default) => GetAuthorizedAsync<IReadOnlyList<TradeTagResponse>>(
            $"/api/tags?includeArchived={includeArchived.ToString().ToLowerInvariant()}", token);
    public Task<TradeTagResponse> CreateTagAsync(SaveTagRequest request, CancellationToken token = default) =>
        PostAuthorizedAsync<SaveTagRequest, TradeTagResponse>("/api/tags", request, token);
    public Task<TradeTagResponse> UpdateTagAsync(Guid id, SaveTagRequest request, CancellationToken token = default) =>
        PutAuthorizedAsync<SaveTagRequest, TradeTagResponse>($"/api/tags/{id:D}", request, token);
    public Task<TradeTagResponse> SetTagArchivedAsync(Guid id, bool archived, CancellationToken token = default) =>
        PostAuthorizedAsync<object, TradeTagResponse>($"/api/tags/{id:D}/{(archived ? "archive" : "reactivate")}", new { }, token);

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

    public Task<WeeklyReviewAiInputPreviewResponse> PreviewWeeklyReviewAiInputAsync(
        Guid accountId, Guid reviewId, WeeklyReviewAiRequest request,
        CancellationToken cancellationToken = default) =>
        PostAuthorizedAsync<WeeklyReviewAiRequest, WeeklyReviewAiInputPreviewResponse>(
            $"/api/trading-accounts/{accountId:D}/weekly-reviews/{reviewId:D}/ai-input-preview",
            request, cancellationToken);

    public Task<WeeklyReviewAiQueueResponse> QueueWeeklyReviewAiAnalysisAsync(
        Guid accountId, Guid reviewId, WeeklyReviewAiRequest request,
        CancellationToken cancellationToken = default) =>
        PostAuthorizedAsync<WeeklyReviewAiRequest, WeeklyReviewAiQueueResponse>(
            $"/api/trading-accounts/{accountId:D}/weekly-reviews/{reviewId:D}/ai-analyses",
            request, cancellationToken);

    public Task<PagedResponse<WeeklyReviewAiAnalysisSummaryResponse>> GetWeeklyReviewAiHistoryAsync(
        Guid accountId, Guid reviewId, int page = 1, int pageSize = 25,
        CancellationToken cancellationToken = default) =>
        GetAuthorizedAsync<PagedResponse<WeeklyReviewAiAnalysisSummaryResponse>>(
            $"/api/trading-accounts/{accountId:D}/weekly-reviews/{reviewId:D}/ai-analyses?page={page}&pageSize={pageSize}",
            cancellationToken);

    public Task<WeeklyReviewAiAnalysisDetailsResponse> GetWeeklyReviewAiAnalysisAsync(
        Guid accountId, Guid reviewId, Guid analysisId,
        CancellationToken cancellationToken = default) =>
        GetAuthorizedAsync<WeeklyReviewAiAnalysisDetailsResponse>(
            $"/api/trading-accounts/{accountId:D}/weekly-reviews/{reviewId:D}/ai-analyses/{analysisId:D}",
            cancellationToken);

    public Task<WeeklyReviewAiStatusResponse> GetWeeklyReviewAiStatusAsync(
        Guid accountId, Guid reviewId, Guid analysisId,
        CancellationToken cancellationToken = default) =>
        GetAuthorizedAsync<WeeklyReviewAiStatusResponse>(
            $"/api/trading-accounts/{accountId:D}/weekly-reviews/{reviewId:D}/ai-analyses/{analysisId:D}/status",
            cancellationToken);

    public Task<WeeklyReviewAiAnalysisSummaryResponse> RetryWeeklyReviewAiAnalysisAsync(
        Guid accountId, Guid reviewId, Guid analysisId,
        CancellationToken cancellationToken = default) =>
        PostAuthorizedAsync<object, WeeklyReviewAiAnalysisSummaryResponse>(
            $"/api/trading-accounts/{accountId:D}/weekly-reviews/{reviewId:D}/ai-analyses/{analysisId:D}/retry",
            new { }, cancellationToken);

    public Task<WeeklyReviewAiAnalysisSummaryResponse> CancelWeeklyReviewAiAnalysisAsync(
        Guid accountId, Guid reviewId, Guid analysisId,
        CancellationToken cancellationToken = default) =>
        PostAuthorizedAsync<object, WeeklyReviewAiAnalysisSummaryResponse>(
            $"/api/trading-accounts/{accountId:D}/weekly-reviews/{reviewId:D}/ai-analyses/{analysisId:D}/cancel",
            new { }, cancellationToken);

    public Task<WeeklyAutomationSettingsResponse> GetWeeklyAutomationSettingsAsync(
        CancellationToken cancellationToken = default) =>
        GetAuthorizedAsync<WeeklyAutomationSettingsResponse>(
            "/api/automation/weekly-review/settings", cancellationToken);

    public Task<WeeklyAutomationSettingsResponse> UpdateWeeklyAutomationSettingsAsync(
        UpdateWeeklyAutomationSettingsRequest request, CancellationToken cancellationToken = default) =>
        PutAuthorizedAsync<UpdateWeeklyAutomationSettingsRequest, WeeklyAutomationSettingsResponse>(
            "/api/automation/weekly-review/settings", request, cancellationToken);

    public Task<WeeklyScheduleOccurrenceResponse> GetNextWeeklyAutomationRunAsync(
        CancellationToken cancellationToken = default) =>
        GetAuthorizedAsync<WeeklyScheduleOccurrenceResponse>(
            "/api/automation/weekly-review/next-run", cancellationToken);

    public Task<PagedResponse<WeeklyAutomationRunResponse>> GetWeeklyAutomationHistoryAsync(
        int page = 1, int pageSize = 25, CancellationToken cancellationToken = default) =>
        GetAuthorizedAsync<PagedResponse<WeeklyAutomationRunResponse>>(
            $"/api/automation/weekly-review/history?page={page}&pageSize={pageSize}", cancellationToken);

    public Task<WeeklyAutomationRunResponse> RetryWeeklyAutomationRunAsync(
        Guid runId, CancellationToken cancellationToken = default) =>
        PostAuthorizedAsync<object, WeeklyAutomationRunResponse>(
            $"/api/automation/weekly-review/history/{runId:D}/retry", new { }, cancellationToken);

    public Task<AiUsageTelemetryResponse> GetAiUsageTelemetryAsync(
        DateOnly from, DateOnly to, CancellationToken cancellationToken = default) =>
        GetAuthorizedAsync<AiUsageTelemetryResponse>(
            $"/api/automation/weekly-review/ai-usage?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}",
            cancellationToken);

    public Task<PagedResponse<NotificationResponse>> GetNotificationsAsync(
        int page = 1, int pageSize = 25, bool? isRead = null,
        CancellationToken cancellationToken = default)
    {
        var readQuery = isRead is null ? string.Empty : $"&isRead={isRead.Value.ToString().ToLowerInvariant()}";
        return GetAuthorizedAsync<PagedResponse<NotificationResponse>>(
            $"/api/notifications?page={page}&pageSize={pageSize}{readQuery}", cancellationToken);
    }

    public Task<UnreadNotificationCountResponse> GetUnreadNotificationCountAsync(
        CancellationToken cancellationToken = default) =>
        GetAuthorizedAsync<UnreadNotificationCountResponse>(
            "/api/notifications/unread-count", cancellationToken);

    public Task<NotificationResponse> MarkNotificationReadAsync(
        Guid notificationId, CancellationToken cancellationToken = default) =>
        PostAuthorizedAsync<object, NotificationResponse>(
            $"/api/notifications/{notificationId:D}/read", new { }, cancellationToken);

    public Task<MarkAllNotificationsReadResponse> MarkAllNotificationsReadAsync(
        CancellationToken cancellationToken = default) =>
        PostAuthorizedAsync<object, MarkAllNotificationsReadResponse>(
            "/api/notifications/read-all", new { }, cancellationToken);

    public Task<IReadOnlyList<FuturesProductResponse>> GetMarketDataProductsAsync(
        CancellationToken cancellationToken = default) =>
        GetAuthorizedAsync<IReadOnlyList<FuturesProductResponse>>("/api/market-data/products", cancellationToken);

    public Task<IReadOnlyList<FuturesContractResponse>> GetMarketDataContractsAsync(string rootSymbol,
        bool activeOnly = false, CancellationToken cancellationToken = default) =>
        GetAuthorizedAsync<IReadOnlyList<FuturesContractResponse>>(
            $"/api/market-data/products/{Uri.EscapeDataString(rootSymbol)}/contracts?activeOnly={activeOnly.ToString().ToLowerInvariant()}", cancellationToken);

    public Task<CurrentContractResponse> GetCurrentMarketDataContractAsync(string rootSymbol,
        FuturesRollRule rollRule = FuturesRollRule.Volume, CancellationToken cancellationToken = default) =>
        GetAuthorizedAsync<CurrentContractResponse>(
            $"/api/market-data/products/{Uri.EscapeDataString(rootSymbol)}/current-contract?rollRule={rollRule}", cancellationToken);

    public Task<IReadOnlyList<MarketBarResponse>> GetMarketBarsAsync(string symbol,
        DateTimeOffset from, DateTimeOffset to, MarketTimeframe timeframe,
        FuturesRollRule rollRule = FuturesRollRule.Volume, int limit = 1000,
        CancellationToken cancellationToken = default) =>
        GetAuthorizedAsync<IReadOnlyList<MarketBarResponse>>(
            $"/api/market-data/bars?symbol={Uri.EscapeDataString(symbol)}&from={Uri.EscapeDataString(from.ToString("O"))}&to={Uri.EscapeDataString(to.ToString("O"))}&timeframe={timeframe}&rollRule={rollRule}&limit={limit}", cancellationToken);

    public Task<MarketDataDiagnosticsResponse> GetMarketDataDiagnosticsAsync(
        CancellationToken cancellationToken = default) =>
        GetAuthorizedAsync<MarketDataDiagnosticsResponse>("/api/market-data/diagnostics", cancellationToken);

    public Task<IReadOnlyList<MarketDataIngestionResponse>> GetMarketDataIngestionsAsync(
        int limit = 25, CancellationToken cancellationToken = default) =>
        GetAuthorizedAsync<IReadOnlyList<MarketDataIngestionResponse>>(
            $"/api/market-data/ingestions?limit={limit}", cancellationToken);

    public Task<IReadOnlyList<MarketDataGapResponse>> GetMarketDataGapsAsync(
        int limit = 100, CancellationToken cancellationToken = default) =>
        GetAuthorizedAsync<IReadOnlyList<MarketDataGapResponse>>(
            $"/api/market-data/gaps?limit={limit}", cancellationToken);

    public Task<MarketDataJobResponse> RequestMarketDataBackfillAsync(RequestMarketDataBackfill request,
        CancellationToken cancellationToken = default) =>
        PostAuthorizedAsync<RequestMarketDataBackfill, MarketDataJobResponse>(
            "/api/market-data/backfills", request, cancellationToken);

    public Task<MarketDataJobResponse> SynchronizeMarketDataCatalogAsync(
        CancellationToken cancellationToken = default) =>
        PostAuthorizedAsync<object, MarketDataJobResponse>("/api/market-data/catalog/sync", new { }, cancellationToken);

    public Task<MarketDataJobResponse> RepairMarketDataGapAsync(Guid gapId,
        CancellationToken cancellationToken = default) =>
        PostAuthorizedAsync<object, MarketDataJobResponse>($"/api/market-data/gaps/{gapId:D}/repair", new { }, cancellationToken);

    public Task<MarketDataJobResponse> LoadSyntheticMarketDataFixtureAsync(
        CancellationToken cancellationToken = default) =>
        PostAuthorizedAsync<object, MarketDataJobResponse>("/api/market-data/synthetic-fixture", new { }, cancellationToken);

    public Task<LiveMarketDataStatusResponse> GetLiveMarketDataStatusAsync(
        CancellationToken cancellationToken = default) =>
        GetAuthorizedAsync<LiveMarketDataStatusResponse>("/api/market-data/live/status", cancellationToken);

    public Task<IReadOnlyList<MarketBarResponse>> GetLiveMarketBarsAsync(string symbol,
        MarketTimeframe timeframe, int count = 300, CancellationToken cancellationToken = default) =>
        GetAuthorizedAsync<IReadOnlyList<MarketBarResponse>>(
            $"/api/market-data/live/bars?symbol={Uri.EscapeDataString(symbol)}&timeframe={TimeframeCode(timeframe)}&count={count}",
            cancellationToken);

    public Task<IReadOnlyList<LivePartialBarResponse>> GetLivePartialBarsAsync(string? symbol = null,
        CancellationToken cancellationToken = default) =>
        GetAuthorizedAsync<IReadOnlyList<LivePartialBarResponse>>(
            $"/api/market-data/live/partial{(string.IsNullOrWhiteSpace(symbol) ? string.Empty : $"?symbol={Uri.EscapeDataString(symbol)}")}",
            cancellationToken);

    public Task<LiveIctContextResponse> GetLiveIctContextAsync(
        CancellationToken cancellationToken = default) =>
        GetAuthorizedAsync<LiveIctContextResponse>("/api/ict/live/context", cancellationToken);

    public Task<IReadOnlyList<LiveIctScenarioResponse>> GetLiveIctScenariosAsync(string? symbol = null,
        IctScenarioState? state = null, int? minimumScore = null,
        CancellationToken cancellationToken = default)
    {
        var query = new List<string>();
        if (!string.IsNullOrWhiteSpace(symbol)) query.Add($"symbol={Uri.EscapeDataString(symbol)}");
        if (state is not null) query.Add($"state={state}");
        if (minimumScore is not null) query.Add($"minimumScore={minimumScore}");
        return GetAuthorizedAsync<IReadOnlyList<LiveIctScenarioResponse>>(
            $"/api/ict/live/scenarios{(query.Count == 0 ? string.Empty : $"?{string.Join('&', query)}")}",
            cancellationToken);
    }

    private static string TimeframeCode(MarketTimeframe timeframe) => timeframe switch
    {
        MarketTimeframe.OneMinute => "1m", MarketTimeframe.TwoMinutes => "2m",
        MarketTimeframe.FiveMinutes => "5m", MarketTimeframe.FifteenMinutes => "15m",
        _ => throw new ArgumentOutOfRangeException(nameof(timeframe), timeframe,
            "Live charts support 1m, 2m, 5m, and 15m."),
    };

    public Task<IctAnalysisRunResponse> RunIctAnalysisAsync(RequestIctAnalysis request,
        CancellationToken cancellationToken = default) =>
        PostAuthorizedAsync<RequestIctAnalysis, IctAnalysisRunResponse>("/api/ict/analyses", request, cancellationToken);

    public Task<IctAnalysisRunResponse> GetIctAnalysisAsync(Guid analysisId,
        CancellationToken cancellationToken = default) =>
        GetAuthorizedAsync<IctAnalysisRunResponse>($"/api/ict/analyses/{analysisId:D}", cancellationToken);

    public Task<IctPagedResponse<IctFeatureResponse>> GetIctFeaturesAsync(Guid analysisId,
        int page = 1, int pageSize = 200, CancellationToken cancellationToken = default) =>
        GetAuthorizedAsync<IctPagedResponse<IctFeatureResponse>>(
            $"/api/ict/analyses/{analysisId:D}/features?page={page}&pageSize={pageSize}", cancellationToken);

    public Task<IctPagedResponse<IctScenarioResponse>> GetIctScenariosAsync(Guid analysisId,
        int page = 1, int pageSize = 100, CancellationToken cancellationToken = default) =>
        GetAuthorizedAsync<IctPagedResponse<IctScenarioResponse>>(
            $"/api/ict/analyses/{analysisId:D}/scenarios?page={page}&pageSize={pageSize}", cancellationToken);

    public Task<IctMarketContextResponse> GetIctContextAsync(string symbol, DateTimeOffset timestamp,
        CancellationToken cancellationToken = default) =>
        GetAuthorizedAsync<IctMarketContextResponse>(
            $"/api/ict/context?symbol={Uri.EscapeDataString(symbol)}&timestamp={Uri.EscapeDataString(timestamp.ToString("O"))}", cancellationToken);

    public Task<IReadOnlyList<IctModelDefinitionResponse>> GetIctModelsAsync(
        CancellationToken cancellationToken = default) =>
        GetAuthorizedAsync<IReadOnlyList<IctModelDefinitionResponse>>("/api/ict/models", cancellationToken);

    public Task<IctMarketAiInputPreviewResponse> PreviewIctMarketAiInputAsync(IctMarketAiRequest request,
        CancellationToken cancellationToken = default) =>
        PostAuthorizedAsync<IctMarketAiRequest, IctMarketAiInputPreviewResponse>(
            "/api/market-analysis/ai-input-preview", request, cancellationToken);

    public Task<IctMarketAiQueueResponse> QueueIctMarketAiAnalysisAsync(IctMarketAiRequest request,
        CancellationToken cancellationToken = default) =>
        PostAuthorizedAsync<IctMarketAiRequest, IctMarketAiQueueResponse>(
            "/api/market-analysis/ai-analyses", request, cancellationToken);

    public Task<PagedResponse<IctMarketAiAnalysisSummaryResponse>> GetIctMarketAiHistoryAsync(
        int page = 1, int pageSize = 25, CancellationToken cancellationToken = default) =>
        GetAuthorizedAsync<PagedResponse<IctMarketAiAnalysisSummaryResponse>>(
            $"/api/market-analysis/ai-analyses?page={page}&pageSize={pageSize}", cancellationToken);

    public Task<IctMarketAiAnalysisDetailsResponse> GetIctMarketAiAnalysisAsync(Guid id,
        CancellationToken cancellationToken = default) =>
        GetAuthorizedAsync<IctMarketAiAnalysisDetailsResponse>(
            $"/api/market-analysis/ai-analyses/{id:D}", cancellationToken);

    public Task<IctMarketAiStatusResponse> GetIctMarketAiStatusAsync(Guid id,
        CancellationToken cancellationToken = default) =>
        GetAuthorizedAsync<IctMarketAiStatusResponse>(
            $"/api/market-analysis/ai-analyses/{id:D}/status", cancellationToken);

    public Task<IctMarketAiAnalysisSummaryResponse> RetryIctMarketAiAnalysisAsync(Guid id,
        CancellationToken cancellationToken = default) =>
        PostAuthorizedAsync<object, IctMarketAiAnalysisSummaryResponse>(
            $"/api/market-analysis/ai-analyses/{id:D}/retry", new { }, cancellationToken);

    public Task<IctMarketAiAnalysisSummaryResponse> CancelIctMarketAiAnalysisAsync(Guid id,
        CancellationToken cancellationToken = default) =>
        PostAuthorizedAsync<object, IctMarketAiAnalysisSummaryResponse>(
            $"/api/market-analysis/ai-analyses/{id:D}/cancel", new { }, cancellationToken);

    public Task<IctMarketAiEvidenceResponse> GetIctMarketAiEvidenceAsync(Guid id,
        CancellationToken cancellationToken = default) =>
        GetAuthorizedAsync<IctMarketAiEvidenceResponse>(
            $"/api/market-analysis/ai-analyses/{id:D}/evidence", cancellationToken);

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

    private async Task<TResponse> PutAuthorizedAsync<TRequest, TResponse>(
        string path, TRequest body, CancellationToken cancellationToken)
    {
        using var response = await SendAuthorizedAsync(() => new(HttpMethod.Put, path)
        {
            Content = JsonContent.Create(body, options: JsonOptions),
        }, retryAfterRefresh: true, cancellationToken);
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
