using System.Text.Json;
using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Exceptions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Entities;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Services;

internal sealed class WeeklyReviewAiJobProcessor(
    ITradingCoachDbContext dbContext,
    IWeeklyReviewAiProvider provider,
    IWeeklyReviewAiPromptCatalog promptCatalog,
    IWeeklyReviewAiOutputValidator validator,
    IAiCostEstimator costEstimator,
    IWeeklyAutomationCompletionService automationCompletion,
    WeeklyReviewAiRuntimeSettings settings,
    IClock clock) : IWeeklyReviewAiJobProcessor
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<bool> ProcessNextAsync(string workerId, CancellationToken cancellationToken)
    {
        if (!settings.Enabled) return false;
        var run = await dbContext.ClaimNextWeeklyReviewAgentRunAsync(
            workerId, clock.UtcNow, settings.LeaseDuration, cancellationToken);
        if (run is null) return false;
        var analysis = await dbContext.FindWeeklyReviewAiAnalysisForProcessingAsync(
            run.WeeklyReviewAiAnalysisId!.Value, cancellationToken)
            ?? throw new InvalidOperationException("Claimed AgentRun has no AI analysis.");
        analysis.Start(run.ClientRequestId!, clock.UtcNow);
        await dbContext.SaveChangesAsync(cancellationToken);

        try
        {
            EnsureStillCurrent(analysis);
            var prompt = promptCatalog.Resolve(analysis.PromptVersion, analysis.OutputSchemaVersion);
            if (prompt.PromptHash != analysis.PromptHash || prompt.OutputSchemaHash != analysis.OutputSchemaHash)
                throw new WeeklyReviewAiProviderException(AiProviderFailureCategory.InvalidConfiguration,
                    "AI_PROMPT_HASH_MISMATCH", "The configured AI prompt resources do not match the queued analysis.", false);
            var request = Request(analysis, run, prompt, false, []);
            var result = await provider.AnalyzeAsync(request, cancellationToken);
            var totalUsage = result.Usage;
            var output = Parse(result.StructuredOutputJson);
            var context = Context(analysis);
            var validation = validator.Validate(output, context);
            var repairUsed = false;
            if (!validation.IsValid && settings.MaxSemanticRepairAttempts > 0)
            {
                repairUsed = true;
                var repaired = await provider.AnalyzeAsync(
                    Request(analysis, run, prompt, true, validation.Errors), cancellationToken);
                totalUsage = Add(totalUsage, repaired.Usage);
                result = repaired;
                output = Parse(result.StructuredOutputJson);
                validation = validator.Validate(output, context);
            }

            if (!validation.IsValid)
            {
                var summary = JsonSerializer.Serialize(new { errors = validation.Errors }, JsonOptions);
                await FailAsync(run, analysis, AiProviderFailureCategory.SemanticValidationFailed,
                    "AI_SEMANTIC_VALIDATION_FAILED", "The AI output failed evidence and safety validation.",
                    transient: false, result.ProviderRequestId, summary, cancellationToken);
                return true;
            }

            var estimate = costEstimator.Estimate(totalUsage, result.Model);
            if (!run.IsLeasedBy(workerId, clock.UtcNow)) return true;
            await using var transaction = await dbContext.BeginTransactionAsync(cancellationToken);
            foreach (var current in await dbContext.ListCurrentWeeklyReviewAiAnalysesAsync(
                         analysis.WeeklyReviewId, cancellationToken))
            {
                if (current.Id != analysis.Id) current.Supersede(clock.UtcNow);
            }
            analysis.Complete(result.Model, output.OverallAssessment, output.ExecutiveSummary, output.MainTheme,
                JsonSerializer.Serialize(output, JsonOptions), null, result.ProviderResponseId,
                result.ProviderRequestId, repairUsed, clock.UtcNow);
            var findings = CreateFindings(analysis, output).ToArray();
            dbContext.AddWeeklyReviewAiFindings(findings);
            run.Complete(result.Model, result.ProviderResponseId, result.ProviderRequestId,
                totalUsage.InputTokens, totalUsage.OutputTokens, totalUsage.CachedInputTokens,
                totalUsage.ReasoningTokens, estimate?.Amount, estimate?.PricingVersion, clock.UtcNow);
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            await automationCompletion.AiCompletedAsync(analysis.Id, cancellationToken);
            return true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (WeeklyReviewAiProviderException exception)
        {
            await FailAsync(run, analysis, exception.Category, exception.ErrorCode,
                exception.Message, exception.IsTransient, exception.ProviderRequestId, null, cancellationToken);
            return true;
        }
        catch (JsonException)
        {
            await FailAsync(run, analysis, AiProviderFailureCategory.StructuredOutputInvalid,
                "AI_STRUCTURED_OUTPUT_INVALID", "The AI provider returned unreadable structured output.",
                false, null, null, cancellationToken);
            return true;
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            await FailAsync(run, analysis, AiProviderFailureCategory.Unknown,
                "AI_PROCESSING_FAILED", "The AI review could not be processed safely.",
                false, null, null, cancellationToken);
            return true;
        }
    }

    private static void EnsureStillCurrent(WeeklyReviewAiAnalysis analysis)
    {
        var review = analysis.WeeklyReview!;
        if (review.IsStale || review.Status != WeeklyReviewStatus.StatisticsCompleted
            || review.InputHash != analysis.WeeklyReviewInputHash)
            throw new WeeklyReviewAiProviderException(AiProviderFailureCategory.InvalidRequest,
                "WEEKLY_REVIEW_CHANGED", "The deterministic weekly review changed before AI processing.", false);
    }

    private WeeklyReviewAiProviderRequest Request(WeeklyReviewAiAnalysis analysis, AgentRun run,
        WeeklyReviewAiPromptAsset prompt, bool repair, IReadOnlyList<string> errors) => new(
        prompt.SystemPrompt,
        prompt.Instructions,
        analysis.InputJson,
        prompt.OutputSchemaJson,
        analysis.PromptVersion,
        analysis.OutputSchemaVersion,
        analysis.Model,
        settings.ReasoningEffort,
        settings.MaxOutputTokens,
        repair ? $"{run.ClientRequestId}-repair" : run.ClientRequestId!,
        repair,
        errors);

    private static WeeklyReviewAiOutput Parse(string json) =>
        JsonSerializer.Deserialize<WeeklyReviewAiOutput>(json, JsonOptions)
        ?? throw new JsonException("Structured output was null.");

    private static WeeklyReviewAiValidationContext Context(WeeklyReviewAiAnalysis analysis)
    {
        var review = analysis.WeeklyReview!;
        var money = new HashSet<decimal>
        {
            review.NetProfitLoss, review.GrossProfit, review.GrossLoss,
        };
        if (review.Expectancy is not null) money.Add(review.Expectancy.Value);
        if (review.AverageWinner is not null) money.Add(review.AverageWinner.Value);
        if (review.AverageLoser is not null) money.Add(review.AverageLoser.Value);
        foreach (var trade in review.TradeSnapshots)
        {
            money.Add(trade.NetProfitLoss); money.Add(trade.GrossProfitLoss);
        }
        return new(analysis.OutputSchemaVersion,
            review.TradeSnapshots.Select(value => value.TradeId).ToHashSet(), review.TradeCount, money);
    }

    private async Task FailAsync(AgentRun run, WeeklyReviewAiAnalysis analysis,
        AiProviderFailureCategory category, string errorCode, string safeReason, bool transient,
        string? providerRequestId, string? validationSummary, CancellationToken cancellationToken)
    {
        var terminal = !transient || run.AttemptCount >= run.MaxAttempts;
        if (!terminal)
        {
            var next = clock.UtcNow.Add(Backoff(run));
            run.ScheduleRetry(category, errorCode, safeReason, next, providerRequestId, clock.UtcNow);
            analysis.ReturnToPendingForAutomaticRetry(clock.UtcNow);
        }
        else
        {
            run.Fail(category, errorCode, safeReason, transient, providerRequestId, clock.UtcNow);
            analysis.Fail(category, errorCode, safeReason, validationSummary, clock.UtcNow);
        }
        await dbContext.SaveChangesAsync(cancellationToken);
        if (terminal)
            await automationCompletion.AiFailedAsync(analysis.Id, errorCode, safeReason, cancellationToken);
    }

    private static TimeSpan Backoff(AgentRun run)
    {
        var seconds = Math.Min(300, 5 * (1 << Math.Min(6, Math.Max(0, run.AttemptCount - 1))));
        var jitter = Math.Abs(run.Id.GetHashCode()) % 4;
        return TimeSpan.FromSeconds(seconds + jitter);
    }

    private static AiUsage Add(AiUsage left, AiUsage right) => new(
        left.InputTokens + right.InputTokens, left.OutputTokens + right.OutputTokens,
        left.CachedInputTokens + right.CachedInputTokens, left.ReasoningTokens + right.ReasoningTokens);

    private static IEnumerable<WeeklyReviewFinding> CreateFindings(
        WeeklyReviewAiAnalysis analysis, WeeklyReviewAiOutput output)
    {
        foreach (var value in Create(output.Strengths, WeeklyFindingType.Strength)) yield return value;
        foreach (var value in Create(output.Weaknesses, WeeklyFindingType.Weakness)) yield return value;
        foreach (var value in Create(output.BehavioralPatterns, WeeklyFindingType.BehavioralPattern)) yield return value;
        foreach (var value in Create(output.RuleViolations, WeeklyFindingType.RuleViolation)) yield return value;
        foreach (var value in Create(output.RiskObservations, WeeklyFindingType.RiskIssue)) yield return value;
        foreach (var priority in output.NextWeekPriorities)
        {
            var finding = new WeeklyReviewFinding(analysis.WeeklyReviewId, WeeklyFindingType.Recommendation,
                FindingSeverity.Informational, FindingSource.AiAgent, priority.Title,
                $"{priority.Action}\n\nRationale: {priority.Rationale}\nSuccess measure: {priority.SuccessMeasure}",
                priority.Action, analysis.CompletedAt!.Value, analysis.Id);
            foreach (var id in priority.SupportingTradeIds.Order()) finding.AddTradeReference(new(finding.Id, id));
            yield return finding;
        }

        IEnumerable<WeeklyReviewFinding> Create(IReadOnlyList<WeeklyReviewAiInsight> values, WeeklyFindingType type)
        {
            foreach (var item in values)
            {
                var severity = System.Enum.Parse<FindingSeverity>(item.Severity, true);
                var finding = new WeeklyReviewFinding(analysis.WeeklyReviewId, type, severity,
                    FindingSource.AiAgent, item.Title,
                    $"{item.Observation}\n\nEvidence: {item.EvidenceSummary}", item.Recommendation,
                    analysis.CompletedAt!.Value, analysis.Id);
                foreach (var id in item.SupportingTradeIds.Order()) finding.AddTradeReference(new(finding.Id, id));
                yield return finding;
            }
        }
    }
}
