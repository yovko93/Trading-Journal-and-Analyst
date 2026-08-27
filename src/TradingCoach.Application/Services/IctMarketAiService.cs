using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Exceptions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Entities;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Services;

internal sealed class IctMarketAiService(ITradingCoachDbContext db,
    IIctMarketAiInputService inputs, IctMarketAiRuntimeSettings settings,
    ICurrentUser currentUser, IClock clock) : IIctMarketAiService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public Task<IctMarketAiInputPreview> PreviewAsync(DateTimeOffset asOfUtc,
        WeeklyReviewAiOutputLanguage language, CancellationToken cancellationToken) =>
        inputs.PreviewAsync(asOfUtc, language, cancellationToken);

    public async Task<QueueIctMarketAiAnalysisResult> QueueAsync(
        QueueIctMarketAiAnalysisCommand command, CancellationToken cancellationToken)
    {
        EnsureExternalUseAllowed();
        var userId = UserId();
        var preview = await inputs.PreviewForUserAsync(userId, command.AsOfUtc,
            command.OutputLanguage, cancellationToken);
        if (!command.ForceNewAnalysis)
        {
            var equivalent = await db.FindEquivalentIctMarketAiAnalysisAsync(userId,
                preview.AnalysisKey, cancellationToken);
            if (equivalent is not null)
                return new(Map(equivalent), false,
                    equivalent.Status == IctMarketAiAnalysisStatus.Completed);
        }

        var generation = await db.GetNextIctMarketAiGenerationAsync(userId,
            preview.AnalysisKey, cancellationToken);
        var now = clock.UtcNow;
        var run = new AgentRun(AgentType.DailyMarketAnalysis, settings.Provider, settings.Model,
            preview.PromptVersion, preview.OutputSchemaVersion, preview.AiInputHash,
            preview.AnalysisKey, settings.MaxJobAttempts, now);
        var marketHash = Hash(preview.Sources.OrderBy(value => value.RootSymbol)
            .Select(value => value.MarketDataInputHash).ToArray());
        var ictHash = Hash(preview.Sources.OrderBy(value => value.RootSymbol)
            .Select(value => value.IctAnalysisInputHash).ToArray());
        var analysis = new IctMarketAiAnalysis(userId, run.Id, preview.AsOfUtc,
            preview.IctConfigurationVersion, marketHash, ictHash, preview.AiInputHash,
            preview.AnalysisKey, generation, settings.Provider, settings.Model,
            preview.PromptVersion, preview.PromptHash, preview.OutputSchemaVersion,
            preview.OutputSchemaHash, command.OutputLanguage, preview.StructuredInputJson, now);
        run.AttachIctMarketAnalysis(analysis.Id);
        var sources = preview.Sources.Select(value => new IctMarketAiAnalysisIctRun(analysis.Id,
            value.IctAnalysisRunId, value.RootSymbol, value.MarketDataInputHash,
            value.IctAnalysisInputHash)).ToArray();
        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        db.AddIctMarketAiAnalysis(analysis, run, sources);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(Map(analysis), true, false);
    }

    public async Task<PagedResult<IctMarketAiAnalysisSummaryModel>> ListAsync(DateTimeOffset? from,
        DateTimeOffset? to, IctMarketAiAnalysisStatus? status, WeeklyReviewAiOutputLanguage? language,
        int page, int pageSize, CancellationToken cancellationToken)
    {
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        var (items, count) = await db.ListIctMarketAiAnalysesAsync(UserId(), from?.ToUniversalTime(),
            to?.ToUniversalTime(), status, language, page, pageSize, cancellationToken);
        return new(items.Select(Map).ToArray(), page, pageSize, count);
    }

    public async Task<IctMarketAiAnalysisDetailsModel?> GetAsync(Guid id,
        CancellationToken cancellationToken)
    {
        var value = await db.FindIctMarketAiAnalysisAsync(id, UserId(), false, cancellationToken);
        return value is null ? null : MapDetails(value);
    }

    public async Task<IctMarketAiStatusModel?> GetStatusAsync(Guid id,
        CancellationToken cancellationToken)
    {
        var value = await db.FindIctMarketAiAnalysisAsync(id, UserId(), false, cancellationToken);
        return value is null ? null : MapStatus(value);
    }

    public async Task<IctMarketAiAnalysisSummaryModel?> RetryAsync(Guid id,
        CancellationToken cancellationToken)
    {
        EnsureExternalUseAllowed();
        var value = await db.FindIctMarketAiAnalysisAsync(id, UserId(), true, cancellationToken);
        if (value is null) return null;
        if (value.IsStale)
            throw Request("ICT_ANALYSIS_STALE", "A stale AI analysis cannot be retried; preview current evidence and queue a new analysis.",
                IctMarketAiRequestErrorKind.Conflict);
        if (value.Status != IctMarketAiAnalysisStatus.Failed)
            throw Request("AI_ANALYSIS_NOT_FAILED", "Only a failed AI market analysis may be retried.",
                IctMarketAiRequestErrorKind.Conflict);
        value.ResetForRetry(clock.UtcNow);
        value.AgentRun!.ResetForExplicitRetry(clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
        return Map(value);
    }

    public async Task<IctMarketAiAnalysisSummaryModel?> CancelAsync(Guid id,
        CancellationToken cancellationToken)
    {
        var value = await db.FindIctMarketAiAnalysisAsync(id, UserId(), true, cancellationToken);
        if (value is null) return null;
        if (value.Status != IctMarketAiAnalysisStatus.Pending)
            throw Request("AI_ANALYSIS_NOT_PENDING", "Only a pending AI market analysis may be cancelled.",
                IctMarketAiRequestErrorKind.Conflict);
        value.Cancel(clock.UtcNow); value.AgentRun!.CancelPending(clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
        return Map(value);
    }

    public async Task<IctMarketAiEvidenceModel?> GetEvidenceAsync(Guid id,
        CancellationToken cancellationToken)
    {
        var value = await db.FindIctMarketAiAnalysisAsync(id, UserId(), false, cancellationToken);
        if (value is null) return null;
        var input = JsonSerializer.Deserialize<IctDailyMarketAnalysisInput>(value.InputJson, JsonOptions)
            ?? throw new JsonException("Persisted market AI input is unreadable.");
        var contexts = new[] { input.Nq, input.Es, input.Ym };
        return new(contexts.SelectMany(item => item.Features).ToArray(),
            contexts.SelectMany(item => item.Scenarios).ToArray());
    }

    internal static IctMarketAiAnalysisSummaryModel Map(IctMarketAiAnalysis value) => new(
        value.Id, value.AgentRunId, value.AsOfUtc, value.Status, value.Model, value.PromptVersion,
        value.OutputSchemaVersion, value.OutputLanguage, value.Generation, value.IsCurrent,
        value.IsStale, value.StaleSince, value.StaleReason, value.NqDecision, value.EsDecision,
        value.YmDecision, value.CreatedAt, value.StartedAt, value.CompletedAt,
        value.AgentRun?.AttemptCount ?? 0, value.AgentRun?.EstimatedCost,
        value.AgentRun?.CostCurrency ?? "USD", value.AiInputHash, value.ErrorCode,
        value.SafeFailureReason);

    internal static IctMarketAiAnalysisDetailsModel MapDetails(IctMarketAiAnalysis value)
    {
        IctMarketAiOutput? output = null;
        if (value.StructuredOutputJson is not null)
            try { output = JsonSerializer.Deserialize<IctMarketAiOutput>(value.StructuredOutputJson, JsonOptions); }
            catch (JsonException) { }
        return new(Map(value), output, value.Sources.OrderBy(item => item.RootSymbol)
                .Select(item => new IctMarketAiSourcePreview(item.IctAnalysisRunId, item.RootSymbol,
                    item.MarketDataInputHash, item.IctAnalysisInputHash)).ToArray(),
            value.IctConfigurationVersion, value.MarketDataInputHash, value.IctAnalysisInputHash,
            value.PromptHash, value.OutputSchemaHash, value.AgentRun?.InputTokens,
            value.AgentRun?.OutputTokens, value.AgentRun?.CachedInputTokens,
            value.AgentRun?.ReasoningTokens, value.WasSemanticRepairUsed,
            value.ProviderResponseId, value.ProviderRequestId, value.ClientRequestId,
            value.ValidationSummaryJson);
    }

    internal static IctMarketAiStatusModel MapStatus(IctMarketAiAnalysis value)
    {
        var run = value.AgentRun!;
        var message = value.Status switch
        {
            IctMarketAiAnalysisStatus.Pending when run.NextAttemptAt is not null => "Queued for a bounded retry.",
            IctMarketAiAnalysisStatus.Pending => "Queued for processing.",
            IctMarketAiAnalysisStatus.Running => "The Worker is interpreting deterministic ICT evidence.",
            IctMarketAiAnalysisStatus.Completed => "AI market analysis completed.",
            IctMarketAiAnalysisStatus.Superseded => "This analysis is historical.",
            IctMarketAiAnalysisStatus.Cancelled => "The queued analysis was cancelled.",
            _ => "AI market analysis failed.",
        };
        return new(value.Id, value.Status, run.AttemptCount, run.MaxAttempts, value.CreatedAt,
            value.StartedAt, run.NextAttemptAt, message, value.ErrorCode, value.SafeFailureReason,
            value.Status == IctMarketAiAnalysisStatus.Failed && !value.IsStale,
            value.Status == IctMarketAiAnalysisStatus.Pending, value.IsStale);
    }

    private void EnsureExternalUseAllowed()
    {
        if (!settings.Enabled)
            throw Request("MARKET_ANALYSIS_AI_DISABLED", "AI market analysis is not enabled on this server.",
                IctMarketAiRequestErrorKind.ServiceUnavailable);
        if (!settings.MarketDataAiUseApproved)
            throw Request("MARKET_DATA_AI_USE_NOT_APPROVED",
                "The deployment owner has not approved market-data use with the external AI provider.",
                IctMarketAiRequestErrorKind.ServiceUnavailable);
    }

    private Guid UserId() => currentUser.IsAuthenticated ? currentUser.UserId
        : throw new UnauthenticatedUserException();
    private static IctMarketAiRequestException Request(string code, string message,
        IctMarketAiRequestErrorKind kind) => new(code, message, kind);
    private static string Hash(params string[] values)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var value in values)
        {
            var bytes = Encoding.UTF8.GetBytes(value); hash.AppendData(BitConverter.GetBytes(bytes.Length));
            hash.AppendData(bytes);
        }
        return Convert.ToHexString(hash.GetHashAndReset());
    }
}
