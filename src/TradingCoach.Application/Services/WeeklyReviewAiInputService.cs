using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Exceptions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Services;

internal sealed class WeeklyReviewAiInputService(
    IWeeklyReviewAiInputBuilder sourceBuilder,
    IWeeklyReviewAiPromptCatalog promptCatalog,
    WeeklyReviewAiRuntimeSettings settings) : IWeeklyReviewAiInputService
{
    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();

    public async Task<WeeklyReviewAiInputPreview?> PreviewAsync(
        Guid tradingAccountId,
        Guid weeklyReviewId,
        WeeklyReviewAiPrivacyOptions privacyOptions,
        CancellationToken cancellationToken)
    {
        var source = await sourceBuilder.BuildAsync(tradingAccountId, weeklyReviewId, cancellationToken);
        if (source is null) return null;
        return Build(source, privacyOptions);
    }

    public async Task<WeeklyReviewAiInputPreview?> PreviewForUserAsync(
        Guid userId,
        Guid tradingAccountId,
        Guid weeklyReviewId,
        WeeklyReviewAiPrivacyOptions privacyOptions,
        CancellationToken cancellationToken)
    {
        var source = await sourceBuilder.BuildForUserAsync(
            userId, tradingAccountId, weeklyReviewId, cancellationToken);
        return source is null ? null : Build(source, privacyOptions);
    }

    private WeeklyReviewAiInputPreview Build(
        WeeklyReviewAiInput source,
        WeeklyReviewAiPrivacyOptions privacyOptions)
    {
        ValidateReadiness(source);
        var prompt = promptCatalog.Resolve(settings.PromptVersion, settings.OutputSchemaVersion);
        var remainingText = settings.TotalUserTextMaximumCharacters;
        var includedTextFields = 0;
        var truncatedFields = 0;
        var excluded = new List<string>();
        if (!privacyOptions.IncludeTradeNotes)
            excluded.AddRange(["trades.notes", "trades.classificationNotes"]);
        if (!privacyOptions.IncludeJournalExcerpts) excluded.Add("trades.journalExcerpt");
        if (!privacyOptions.IncludeSetupDescriptions) excluded.Add("trades.setupDescription");
        if (!privacyOptions.IncludeMistakeNotes) excluded.Add("trades.mistakes.notes");

        var trades = source.Trades
            .OrderBy(trade => trade.ClosedAt)
            .ThenBy(trade => trade.TradeId)
            .Select(trade =>
            {
                var notes = Text(trade.Notes, privacyOptions.IncludeTradeNotes,
                    settings.TradeNotesMaximumCharacters, ref remainingText, ref includedTextFields, ref truncatedFields);
                var classificationNotes = Text(trade.ClassificationNotes, privacyOptions.IncludeTradeNotes,
                    settings.ClassificationNotesMaximumCharacters, ref remainingText, ref includedTextFields, ref truncatedFields);
                var journalExcerpt = Text(trade.JournalExcerpt, privacyOptions.IncludeJournalExcerpts,
                    settings.JournalExcerptMaximumCharacters, ref remainingText, ref includedTextFields, ref truncatedFields);
                var setupDescription = Text(trade.SetupDescription, privacyOptions.IncludeSetupDescriptions,
                    settings.SetupDescriptionMaximumCharacters, ref remainingText, ref includedTextFields, ref truncatedFields);
                var mistakes = (trade.Mistakes ?? [])
                    .OrderBy(value => value, StringComparer.Ordinal)
                    .Select(value => ParseMistake(value, privacyOptions.IncludeMistakeNotes,
                        ref remainingText, ref includedTextFields, ref truncatedFields))
                    .ToArray();
                return new SafeTradeInput(
                    trade.TradeId,
                    trade.ClosedAt,
                    trade.Instrument,
                    trade.ContractSymbol,
                    trade.Direction.ToString(),
                    trade.SetupName,
                    setupDescription,
                    trade.Session.ToString(),
                    trade.FollowedTradingPlan,
                    trade.NetProfitLoss,
                    trade.RMultiple,
                    trade.PrimaryEmotion?.ToString(),
                    trade.DurationMinutes,
                    (trade.Tags ?? []).OrderBy(value => value, StringComparer.Ordinal).ToArray(),
                    mistakes,
                    notes,
                    classificationNotes,
                    journalExcerpt);
            })
            .ToArray();

        var exactInput = new SafeWeeklyInput(
            source.Summary.Id,
            source.Summary.AccountName,
            source.Currency,
            source.WeekStartDate,
            source.WeekEndDate,
            source.TimeZoneId,
            source.PeriodStartUtc,
            source.PeriodEndUtc,
            privacyOptions.OutputLanguage.ToString(),
            new SafeSummaryInput(
                source.Summary.TradeCount,
                source.Summary.NetProfitLoss,
                source.Summary.WinRate,
                source.Summary.ProfitFactor,
                source.Summary.Expectancy,
                source.Summary.AverageRMultiple,
                source.Summary.MaximumDrawdown,
                source.Summary.PlanAdherenceRate),
            source.Breakdowns.OrderBy(value => value.Dimension).ThenBy(value => value.Key)
                .Select(value => new SafeBreakdownInput(value.Dimension.ToString(), value.Key, value.DisplayName,
                    value.TradeCount, value.NetProfitLoss, value.WinRate, value.ProfitFactor, value.Expectancy,
                    value.AverageRMultiple, value.PlanAdherenceRate)).ToArray(),
            trades,
            source.DeterministicFindings.OrderBy(value => value.FindingType).ThenBy(value => value.Title)
                .Select(value => new SafeFindingInput(value.FindingType.ToString(), value.Severity.ToString(),
                    value.Title, value.Description, value.Recommendation,
                    value.SupportingTradeIds.Order().ToArray())).ToArray(),
            source.CalculationVersion,
            source.InputHash);
        var json = JsonSerializer.Serialize(exactInput, JsonOptions);
        var aiInputHash = Hash(
            source.Summary.Id.ToString("D"), source.InputHash, source.CalculationVersion,
            prompt.PromptVersion, prompt.PromptHash, prompt.OutputSchemaVersion, prompt.OutputSchemaHash,
            settings.Model, privacyOptions.IncludeTradeNotes.ToString(),
            privacyOptions.IncludeJournalExcerpts.ToString(), privacyOptions.IncludeSetupDescriptions.ToString(),
            privacyOptions.IncludeMistakeNotes.ToString(), privacyOptions.OutputLanguage.ToString(), json);
        var analysisKey = Hash(source.Summary.Id.ToString("D"), aiInputHash, prompt.PromptVersion,
            prompt.OutputSchemaVersion, settings.Model, privacyOptions.OutputLanguage.ToString());
        return new(
            json,
            trades.Length,
            includedTextFields,
            excluded,
            truncatedFields,
            Encoding.UTF8.GetByteCount(json),
            aiInputHash,
            source.InputHash,
            prompt.PromptVersion,
            prompt.PromptHash,
            prompt.OutputSchemaVersion,
            prompt.OutputSchemaHash,
            settings.Model,
            analysisKey,
            privacyOptions);
    }

    private static void ValidateReadiness(WeeklyReviewAiInput source)
    {
        if (source.Summary.IsStale)
            throw new WeeklyReviewAiRequestException("WEEKLY_REVIEW_STALE",
                "Recalculate deterministic statistics before requesting an AI review.", WeeklyReviewAiRequestErrorKind.Conflict);
        if (source.Summary.Status != WeeklyReviewStatus.StatisticsCompleted)
            throw new WeeklyReviewAiRequestException("WEEKLY_REVIEW_NOT_READY",
                "Weekly statistics must be completed before requesting an AI review.", WeeklyReviewAiRequestErrorKind.Conflict);
        if (string.IsNullOrWhiteSpace(source.InputHash) || string.IsNullOrWhiteSpace(source.CalculationVersion))
            throw new WeeklyReviewAiRequestException("WEEKLY_REVIEW_INPUT_MISSING",
                "The weekly review is missing its deterministic version or input hash.", WeeklyReviewAiRequestErrorKind.Conflict);
        if (source.Trades.Count == 0)
            throw new WeeklyReviewAiRequestException("WEEKLY_REVIEW_HAS_NO_TRADES",
                "A weekly AI review requires at least one persisted trade snapshot.");
    }

    private SafeMistakeInput ParseMistake(string value, bool includeNotes, ref int remaining,
        ref int included, ref int truncated)
    {
        var parts = value.Split('|', 3, StringSplitOptions.TrimEntries);
        return new(parts.ElementAtOrDefault(0) ?? value, parts.ElementAtOrDefault(1) ?? "Unknown",
            Text(parts.ElementAtOrDefault(2), includeNotes, settings.MistakeNotesMaximumCharacters,
                ref remaining, ref included, ref truncated));
    }

    private static BoundedText? Text(string? value, bool include, int perFieldMaximum, ref int remaining,
        ref int included, ref int truncated)
    {
        if (!include || string.IsNullOrWhiteSpace(value)) return null;
        var clean = value.Trim();
        var maximum = Math.Max(0, Math.Min(perFieldMaximum, remaining));
        var bounded = TruncateScalars(clean, maximum);
        remaining -= bounded.ScalarCount;
        included++;
        if (bounded.WasTruncated) truncated++;
        return new(bounded.Value, bounded.WasTruncated);
    }

    internal static (string Value, bool WasTruncated, int ScalarCount) TruncateScalars(string value, int maximum)
    {
        if (maximum <= 0) return (string.Empty, value.Length > 0, 0);
        var builder = new StringBuilder(Math.Min(value.Length, maximum));
        var count = 0;
        foreach (var rune in value.EnumerateRunes())
        {
            if (count == maximum) return (builder.ToString(), true, count);
            builder.Append(rune.ToString());
            count++;
        }

        return (builder.ToString(), false, count);
    }

    private static string Hash(params string[] values)
    {
        var canonical = new StringBuilder();
        foreach (var value in values)
            canonical.Append(value.Length.ToString(CultureInfo.InvariantCulture)).Append(':').Append(value).Append('|');
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical.ToString()))).ToLowerInvariant();
    }

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }

    private sealed record BoundedText(string Value, bool WasTruncated);
    private sealed record SafeMistakeInput(string Name, string Severity, BoundedText? Notes);
    private sealed record SafeSummaryInput(int TradeCount, decimal NetProfitLoss, decimal? WinRate,
        decimal? ProfitFactor, decimal? Expectancy, decimal? AverageRMultiple, decimal? MaximumDrawdown,
        decimal? PlanAdherenceRate);
    private sealed record SafeBreakdownInput(string Dimension, string Key, string DisplayName, int TradeCount,
        decimal NetProfitLoss, decimal? WinRate, decimal? ProfitFactor, decimal? Expectancy,
        decimal? AverageRMultiple, decimal? PlanAdherenceRate);
    private sealed record SafeFindingInput(string Type, string Severity, string Title, string Description,
        string? Recommendation, IReadOnlyList<Guid> SupportingTradeIds);
    private sealed record SafeTradeInput(Guid TradeId, DateTimeOffset ClosedAt, string Instrument,
        string? ContractSymbol, string Direction, string? SetupName, BoundedText? SetupDescription,
        string Session, bool FollowedTradingPlan, decimal NetProfitLoss, decimal? RMultiple,
        string? PrimaryEmotion, decimal DurationMinutes, IReadOnlyList<string> Tags,
        IReadOnlyList<SafeMistakeInput> Mistakes, BoundedText? Notes, BoundedText? ClassificationNotes,
        BoundedText? JournalExcerpt);
    private sealed record SafeWeeklyInput(Guid WeeklyReviewId, string AccountName, string Currency,
        DateOnly WeekStartDate, DateOnly WeekEndDate, string TimeZoneId, DateTimeOffset PeriodStartUtc,
        DateTimeOffset PeriodEndUtc, string OutputLanguage, SafeSummaryInput Summary,
        IReadOnlyList<SafeBreakdownInput> Breakdowns, IReadOnlyList<SafeTradeInput> Trades,
        IReadOnlyList<SafeFindingInput> DeterministicFindings, string CalculationVersion,
        string WeeklyReviewInputHash);
}
