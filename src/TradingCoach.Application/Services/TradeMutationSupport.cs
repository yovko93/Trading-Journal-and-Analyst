using System.Text.Json;
using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Exceptions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Entities;
using TradingCoach.Domain.Enums;
using TradingCoach.Domain.Exceptions;

namespace TradingCoach.Application.Services;

internal static class TradeMutationSupport
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static Guid RequiredUser(ICurrentUser currentUser) => currentUser.IsAuthenticated
        ? currentUser.UserId
        : throw new UnauthenticatedUserException();

    public static void VerifyToken(Trade trade, string expected)
    {
        if (string.IsNullOrWhiteSpace(expected))
            throw new DomainValidationException("Expected concurrency token is required.");
        if (!Guid.TryParse(expected, out var token) || token != trade.MetadataVersion)
            throw new TradeConcurrencyException(trade.Id);
    }

    public static string Token(Trade trade) => trade.MetadataVersion.ToString("N");

    public static string Json(object value) => JsonSerializer.Serialize(value, JsonOptions);

    public static TradeClassificationModel Map(Trade trade)
    {
        var reviews = trade.WeeklyReviewSnapshots.Select(value => value.WeeklyReview)
            .Where(value => value is not null).DistinctBy(value => value!.Id).ToArray();
        return new(
            trade.Id, trade.TradingAccountId, trade.ReviewStatus, trade.ReviewedAt, trade.FrozenAt,
            trade.ClassificationUpdatedAt, Token(trade), trade.TradingSetupId, trade.SetupName,
            trade.Session, trade.HigherTimeframeBias, trade.FollowedTradingPlan, trade.PlannedRiskAmount,
            trade.InitialStopPrice, trade.PlannedTargetPrice, trade.Notes, trade.ClassificationNotes,
            trade.TradeTags.Where(value => value.Tag is not null).OrderBy(value => value.Tag!.Name)
                .Select(value => new TradeTagModel(value.TagId, value.Tag!.Name, value.Tag.Description,
                    value.Tag.IsActive, value.Tag.IsArchived, value.Tag.TradeTags.Count)).ToArray(),
            trade.TradeMistakes.Where(value => value.TradingMistake is not null)
                .OrderBy(value => value.TradingMistake!.Name)
                .Select(value => new AssignedTradeMistakeModel(value.TradingMistakeId,
                    value.TradingMistake!.Name, value.TradingMistake.Category, value.Severity, value.Notes)).ToArray(),
            reviews.Length,
            reviews.Count(value => value!.IsStale));
    }
}
