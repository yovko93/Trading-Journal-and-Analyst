using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Models;

namespace TradingCoach.Application.Services;

public sealed class WeeklyInputHasher : IWeeklyInputHasher
{
    public string Calculate(IReadOnlyCollection<WeeklyTradeInput> trades)
    {
        var canonical = new StringBuilder();
        foreach (var trade in trades
                     .OrderBy(item => item.ClosedAt)
                     .ThenBy(item => item.OpenedAt)
                     .ThenBy(item => item.TradeId))
        {
            Append(canonical, trade.TradeId.ToString("D"));
            Append(canonical, trade.OpenedAt.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture));
            Append(canonical, trade.ClosedAt.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture));
            Append(canonical, trade.Instrument);
            Append(canonical, trade.ContractSymbol);
            Append(canonical, trade.Direction.ToString());
            Append(canonical, trade.Session.ToString());
            Append(canonical, trade.HigherTimeframeBias.ToString());
            Append(canonical, trade.SetupName);
            Append(canonical, trade.SetupDescription);
            Append(canonical, trade.SetupDescriptionTruncated ? "1" : "0");
            Append(canonical, trade.FollowedTradingPlan ? "1" : "0");
            Append(canonical, Decimal(trade.EnteredQuantity));
            Append(canonical, Decimal(trade.ExitedQuantity));
            Append(canonical, Decimal(trade.AverageEntryPrice));
            Append(canonical, Decimal(trade.AverageExitPrice));
            Append(canonical, Decimal(trade.GrossProfitLoss));
            Append(canonical, Decimal(trade.Commission));
            Append(canonical, Decimal(trade.Fees));
            Append(canonical, Decimal(trade.NetProfitLoss));
            Append(canonical, Decimal(trade.PlannedRiskAmount));
            Append(canonical, Decimal(trade.RMultiple));
            Append(canonical, Decimal(trade.DurationMinutes));
            Append(canonical, trade.PrimaryEmotion?.ToString());
            Append(canonical, trade.ConfidenceScore?.ToString(CultureInfo.InvariantCulture));
            Append(canonical, trade.DisciplineScore?.ToString(CultureInfo.InvariantCulture));
            foreach (var tag in trade.Tags ?? []) Append(canonical, $"tag:{tag}");
            foreach (var mistake in trade.Mistakes ?? []) Append(canonical, $"mistake:{mistake}");
            Append(canonical, trade.Notes);
            Append(canonical, trade.NotesTruncated ? "1" : "0");
            Append(canonical, trade.JournalExcerpt);
            Append(canonical, trade.JournalExcerptTruncated ? "1" : "0");
            Append(canonical, trade.ClassificationNotes);
            Append(canonical, trade.ClassificationNotesTruncated ? "1" : "0");
            canonical.Append('\n');
        }

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical.ToString())))
            .ToLowerInvariant();
    }

    private static string? Decimal(decimal? value) =>
        value?.ToString("0.############################", CultureInfo.InvariantCulture);

    private static void Append(StringBuilder target, string? value)
    {
        value ??= string.Empty;
        target.Append(value.Length)
            .Append(':')
            .Append(value)
            .Append('|');
    }
}
