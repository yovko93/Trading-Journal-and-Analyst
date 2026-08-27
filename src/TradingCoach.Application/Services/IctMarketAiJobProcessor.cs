using System.Text.Json;
using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Exceptions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Entities;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Services;

internal sealed class IctMarketAiJobProcessor(ITradingCoachDbContext db,
    IIctMarketAnalysisAiProvider provider, IIctMarketAiPromptCatalog prompts,
    IIctMarketAiOutputValidator validator, IAiCostEstimator costEstimator,
    IctMarketAiRuntimeSettings settings, IClock clock) : IIctMarketAiJobProcessor
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<bool> ProcessNextAsync(string workerId, CancellationToken cancellationToken)
    {
        if (!settings.Enabled || !settings.MarketDataAiUseApproved) return false;
        var run = await db.ClaimNextIctMarketAgentRunAsync(workerId, clock.UtcNow,
            settings.LeaseDuration, cancellationToken);
        if (run is null) return false;
        var analysis = await db.FindIctMarketAiAnalysisForProcessingAsync(
            run.IctMarketAiAnalysisId!.Value, cancellationToken)
            ?? throw new InvalidOperationException("Claimed market AgentRun has no analysis.");
        analysis.Start(run.ClientRequestId!, clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
        try
        {
            EnsureSourcesCurrent(analysis);
            var prompt = prompts.Resolve(analysis.PromptVersion, analysis.OutputSchemaVersion);
            if (prompt.PromptHash != analysis.PromptHash || prompt.OutputSchemaHash != analysis.OutputSchemaHash)
                throw new IctMarketAiProviderException(AiProviderFailureCategory.InvalidConfiguration,
                    "AI_PROMPT_HASH_MISMATCH", "Configured prompt resources do not match the queued market analysis.", false);
            var input = JsonSerializer.Deserialize<IctDailyMarketAnalysisInput>(analysis.InputJson, JsonOptions)
                ?? throw new JsonException("Persisted market AI input was null.");
            var context = new IctMarketAiValidationContext(analysis.OutputSchemaVersion, analysis.AsOfUtc, input);
            var result = await provider.AnalyzeAsync(Request(analysis, run, prompt, false, []), cancellationToken);
            var usage = result.Usage;
            var output = Parse(result.StructuredOutputJson);
            var validation = validator.Validate(output, context);
            var repairUsed = false;
            if (!validation.IsValid && settings.MaxSemanticRepairAttempts > 0)
            {
                repairUsed = true;
                var repaired = await provider.AnalyzeAsync(Request(analysis, run, prompt, true,
                    validation.Errors), cancellationToken);
                usage = Add(usage, repaired.Usage); result = repaired;
                output = Parse(result.StructuredOutputJson);
                validation = validator.Validate(output, context);
            }
            if (!validation.IsValid)
            {
                var summary = JsonSerializer.Serialize(new { errors = validation.Errors }, JsonOptions);
                await FailAsync(run, analysis, AiProviderFailureCategory.SemanticValidationFailed,
                    "AI_SEMANTIC_VALIDATION_FAILED", "The AI output failed evidence and safety validation.",
                    false, result.ProviderRequestId, summary, cancellationToken);
                return true;
            }
            if (!run.IsLeasedBy(workerId, clock.UtcNow)) return true;
            var estimate = costEstimator.Estimate(usage, result.Model);
            await using var transaction = await db.BeginTransactionAsync(cancellationToken);
            foreach (var current in await db.ListCurrentIctMarketAiAnalysesAsync(analysis.UserId,
                         analysis.AsOfUtc, cancellationToken))
                if (current.Id != analysis.Id) current.Supersede(clock.UtcNow);
            var instruments = output.Instruments.ToDictionary(value => value.Symbol,
                StringComparer.OrdinalIgnoreCase);
            analysis.Complete(result.Model, JsonSerializer.Serialize(output, JsonOptions), null,
                result.ProviderResponseId, result.ProviderRequestId, repairUsed,
                instruments["NQ"].Decision, instruments["ES"].Decision,
                instruments["YM"].Decision, clock.UtcNow);
            run.Complete(result.Model, result.ProviderResponseId, result.ProviderRequestId,
                usage.InputTokens, usage.OutputTokens, usage.CachedInputTokens, usage.ReasoningTokens,
                estimate?.Amount, estimate?.PricingVersion, clock.UtcNow);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (IctMarketAiProviderException exception)
        {
            await FailAsync(run, analysis, exception.Category, exception.ErrorCode, exception.Message,
                exception.IsTransient, exception.ProviderRequestId, null, cancellationToken);
        }
        catch (JsonException)
        {
            await FailAsync(run, analysis, AiProviderFailureCategory.StructuredOutputInvalid,
                "AI_STRUCTURED_OUTPUT_INVALID", "The AI provider returned unreadable structured output.",
                false, null, null, cancellationToken);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            await FailAsync(run, analysis, AiProviderFailureCategory.Unknown,
                "AI_PROCESSING_FAILED", "The AI market analysis could not be processed safely.",
                false, null, null, cancellationToken);
        }
        return true;
    }

    private static void EnsureSourcesCurrent(IctMarketAiAnalysis analysis)
    {
        if (analysis.IsStale || analysis.Sources.Count != 3)
            throw new IctMarketAiProviderException(AiProviderFailureCategory.InvalidRequest,
                "ICT_ANALYSIS_STALE", "A deterministic ICT source became stale before AI processing.", false);
        foreach (var source in analysis.Sources)
            if (source.IctAnalysisRun is null || source.IctAnalysisRun.IsStale
                || source.IctAnalysisRun.MarketDataInputHash != source.MarketDataInputHash
                || source.IctAnalysisRun.AnalysisInputHash != source.IctAnalysisInputHash
                || source.IctAnalysisRun.ConfigurationVersion != analysis.IctConfigurationVersion)
                throw new IctMarketAiProviderException(AiProviderFailureCategory.InvalidRequest,
                    "ICT_ANALYSIS_STALE", "A deterministic ICT source changed before AI processing.", false);
    }

    private IctMarketAnalysisAiProviderRequest Request(IctMarketAiAnalysis analysis, AgentRun run,
        IctMarketAiPromptAsset prompt, bool repair, IReadOnlyList<string> errors) => new(
        prompt.SystemPrompt, prompt.Instructions, analysis.InputJson, prompt.OutputSchemaJson,
        analysis.PromptVersion, analysis.OutputSchemaVersion, analysis.Model,
        settings.ReasoningEffort, settings.MaxOutputTokens,
        repair ? $"{run.ClientRequestId}-repair" : run.ClientRequestId!, repair, errors);

    private static IctMarketAiOutput Parse(string json) =>
        JsonSerializer.Deserialize<IctMarketAiOutput>(json, JsonOptions)
        ?? throw new JsonException("Structured output was null.");

    private async Task FailAsync(AgentRun run, IctMarketAiAnalysis analysis,
        AiProviderFailureCategory category, string code, string reason, bool transient,
        string? providerRequestId, string? validation, CancellationToken cancellationToken)
    {
        var terminal = !transient || run.AttemptCount >= run.MaxAttempts;
        if (terminal)
        {
            run.Fail(category, code, reason, transient, providerRequestId, clock.UtcNow);
            analysis.Fail(category, code, reason, validation, clock.UtcNow);
        }
        else
        {
            run.ScheduleRetry(category, code, reason, clock.UtcNow.Add(Backoff(run)),
                providerRequestId, clock.UtcNow);
            analysis.ReturnToPendingForAutomaticRetry(clock.UtcNow);
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    private static TimeSpan Backoff(AgentRun run) => TimeSpan.FromSeconds(
        Math.Min(300, 5 * (1 << Math.Min(6, Math.Max(0, run.AttemptCount - 1))))
        + Math.Abs(run.Id.GetHashCode()) % 4);
    private static AiUsage Add(AiUsage left, AiUsage right) => new(
        left.InputTokens + right.InputTokens, left.OutputTokens + right.OutputTokens,
        left.CachedInputTokens + right.CachedInputTokens,
        left.ReasoningTokens + right.ReasoningTokens);
}
