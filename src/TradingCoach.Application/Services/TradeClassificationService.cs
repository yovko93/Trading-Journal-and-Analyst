using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Exceptions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Entities;
using TradingCoach.Domain.Enums;
using TradingCoach.Domain.Exceptions;

namespace TradingCoach.Application.Services;

internal sealed class TradeClassificationService(
    ITradingCoachDbContext dbContext,
    ICurrentUser currentUser,
    IClock clock,
    IWeeklyReviewStalenessService staleness) : ITradeClassificationService
{
    private static readonly string[] ReviewStatusField = ["reviewStatus"];
    public async Task<TradeClassificationModel?> GetAsync(Guid tradeId, CancellationToken token)
    {
        var trade = await dbContext.FindTradeAsync(tradeId, UserId(), true, token);
        return trade is null ? null : TradeMutationSupport.Map(trade);
    }

    public async Task<TradeClassificationModel> UpdateAsync(UpdateTradeClassificationCommand command, CancellationToken token)
    {
        var userId = UserId();
        var trade = await FindAsync(command.TradeId, userId, token);
        TradeMutationSupport.VerifyToken(trade, command.ExpectedConcurrencyToken);
        ValidateText(command.Notes, 8000, "Trade notes");
        ValidateText(command.ClassificationNotes, 4000, "Classification notes");

        var setup = command.TradingSetupId is null ? null
            : await dbContext.FindTradingSetupAsync(command.TradingSetupId.Value, userId, token)
                ?? throw new EntityNotFoundException("TradingSetup", command.TradingSetupId.Value);
        if (setup is { IsArchived: true } && trade.TradingSetupId != setup.Id)
            throw new DomainValidationException("Archived setups cannot be assigned to a trade.");

        var requestedTagIds = command.TagIds.Distinct().ToArray();
        if (requestedTagIds.Length != command.TagIds.Count)
            throw new DomainValidationException("A tag cannot be assigned more than once.");
        var tags = new List<Tag>();
        foreach (var id in requestedTagIds)
        {
            var value = await dbContext.FindTagAsync(id, userId, token)
                ?? throw new EntityNotFoundException("Tag", id);
            if (value.IsArchived && trade.TradeTags.All(item => item.TagId != id))
                throw new DomainValidationException("Archived tags cannot be assigned to a trade.");
            tags.Add(value);
        }

        var duplicateMistake = command.Mistakes.GroupBy(value => value.TradingMistakeId).FirstOrDefault(group => group.Count() > 1);
        if (duplicateMistake is not null)
            throw new DomainValidationException("A mistake cannot be assigned more than once.");
        var mistakeDefinitions = new Dictionary<Guid, TradingMistake>();
        foreach (var item in command.Mistakes)
        {
            ValidateText(item.Notes, 1000, "Mistake notes");
            var value = await dbContext.FindTradingMistakeAsync(item.TradingMistakeId, userId, token)
                ?? throw new EntityNotFoundException("TradingMistake", item.TradingMistakeId);
            if (value.IsArchived && trade.TradeMistakes.All(existing => existing.TradingMistakeId != value.Id))
                throw new DomainValidationException("Archived mistakes cannot be assigned to a trade.");
            mistakeDefinitions.Add(value.Id, value);
        }

        await using var transaction = await dbContext.BeginTransactionAsync(token);
        var before = Snapshot(trade);
        var coreChanged = trade.ApplyClassification(command.TradingSetupId, setup?.Name, command.Session,
            command.HigherTimeframeBias, command.FollowedTradingPlan, command.PlannedRiskAmount,
            command.InitialStopPrice, command.PlannedTargetPrice, command.Notes,
            command.ClassificationNotes, command.ReviewStatus, userId, clock.UtcNow);
        var assignmentChanged = SynchronizeTags(trade, tags, clock.UtcNow)
            | SynchronizeMistakes(trade, command.Mistakes, clock.UtcNow);
        if (!coreChanged && assignmentChanged) trade.TouchUserMetadata(clock.UtcNow);

        var after = Snapshot(trade);
        var fields = before.Keys.Where(key => before[key] != after[key]).ToArray();
        if (fields.Length == 0)
        {
            await transaction.CommitAsync(token);
            return TradeMutationSupport.Map(trade);
        }

        dbContext.AddTradeAudit(new TradeChangeAudit(trade.Id, trade.TradingAccountId, userId,
            TradeChangeType.ClassificationUpdated, TradeMutationSupport.Json(fields),
            TradeMutationSupport.Json(Select(before, fields)), TradeMutationSupport.Json(Select(after, fields)),
            null, clock.UtcNow));
        if (fields.Any(IsWeeklyInputField))
            await staleness.MarkAffectedReviewsStaleAsync(trade.Id, trade.TradingAccountId, trade.ClosedAt,
                "Trade classification data used by this review changed.", token);
        await dbContext.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return TradeMutationSupport.Map(trade);
    }

    public async Task<TradeClassificationModel> FreezeAsync(FreezeTradeCommand command, CancellationToken token)
    {
        var userId = UserId();
        var trade = await FindAsync(command.TradeId, userId, token);
        TradeMutationSupport.VerifyToken(trade, command.ExpectedConcurrencyToken);
        await using var transaction = await dbContext.BeginTransactionAsync(token);
        var previous = trade.ReviewStatus.ToString();
        trade.Freeze(userId, clock.UtcNow);
        AddLifecycleAudit(trade, userId, TradeChangeType.TradeFrozen, previous, trade.ReviewStatus.ToString(), null);
        await dbContext.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return TradeMutationSupport.Map(trade);
    }

    public async Task<TradeClassificationModel> UnfreezeAsync(UnfreezeTradeCommand command, CancellationToken token)
    {
        var userId = UserId();
        var trade = await FindAsync(command.TradeId, userId, token);
        TradeMutationSupport.VerifyToken(trade, command.ExpectedConcurrencyToken);
        await using var transaction = await dbContext.BeginTransactionAsync(token);
        var previous = trade.ReviewStatus.ToString();
        trade.Unfreeze(command.Reason, userId, clock.UtcNow);
        AddLifecycleAudit(trade, userId, TradeChangeType.TradeUnfrozen, previous, trade.ReviewStatus.ToString(), command.Reason);
        await dbContext.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return TradeMutationSupport.Map(trade);
    }

    public async Task<BulkClassificationResult> BulkUpdateAsync(BulkClassificationCommand command, CancellationToken token)
    {
        if (command.Items.Count is < 1 or > 50)
            throw new DomainValidationException("Bulk classification requires between 1 and 50 trades.");
        if (command.Items.Select(value => value.TradeId).Distinct().Count() != command.Items.Count)
            throw new DomainValidationException("A trade cannot appear more than once in a bulk request.");

        var results = new List<BulkClassificationItemResult>();
        foreach (var item in command.Items)
        {
            try
            {
                var current = await GetAsync(item.TradeId, token)
                    ?? throw new EntityNotFoundException("Trade", item.TradeId);
                var setupId = current.TradingSetupId;
                var session = current.Session;
                var bias = current.HigherTimeframeBias;
                var followed = current.FollowedTradingPlan;
                var reviewStatus = current.ReviewStatus;
                var tagIds = current.Tags.Select(value => value.Id).ToHashSet();
                switch (command.Operation)
                {
                    case BulkClassificationOperation.AssignSetup:
                        setupId = string.IsNullOrWhiteSpace(command.Value) ? null
                            : Guid.TryParse(command.Value, out var setupValue) ? setupValue
                            : throw new DomainValidationException("Bulk setup value must be a setup ID or empty.");
                        break;
                    case BulkClassificationOperation.AssignSession:
                        if (!Enum.TryParse<TradingSession>(command.Value, true, out session))
                            throw new DomainValidationException("Bulk session value is invalid.");
                        break;
                    case BulkClassificationOperation.AssignBias:
                        if (!Enum.TryParse<MarketBias>(command.Value, true, out bias))
                            throw new DomainValidationException("Bulk bias value is invalid.");
                        break;
                    case BulkClassificationOperation.AssignFollowedPlan:
                        if (!bool.TryParse(command.Value, out followed))
                            throw new DomainValidationException("Bulk plan-adherence value must be true or false.");
                        break;
                    case BulkClassificationOperation.AttachTag:
                        if (!Guid.TryParse(command.Value, out var tagId))
                            throw new DomainValidationException("Bulk tag value must be a tag ID.");
                        tagIds.Add(tagId);
                        break;
                    case BulkClassificationOperation.SetReviewStatus:
                        if (!Enum.TryParse<TradeReviewStatus>(command.Value, true, out reviewStatus)
                            || reviewStatus is not (TradeReviewStatus.InReview or TradeReviewStatus.Reviewed))
                            throw new DomainValidationException("Bulk review status may only be InReview or Reviewed.");
                        break;
                    default:
                        throw new DomainValidationException("Bulk classification operation is invalid.");
                }

                var updated = await UpdateAsync(new UpdateTradeClassificationCommand(item.TradeId,
                    setupId, session, bias, followed, current.PlannedRiskAmount, current.InitialStopPrice,
                    current.PlannedTargetPrice, current.Notes, current.ClassificationNotes, reviewStatus,
                    tagIds.ToArray(), current.Mistakes.Select(value => new TradeMistakeAssignmentCommand(
                        value.Id, value.Severity, value.Notes)).ToArray(), item.ExpectedConcurrencyToken), token);
                results.Add(new(item.TradeId, true, null, null, updated.ConcurrencyToken));
            }
            catch (TradeConcurrencyException exception)
            {
                results.Add(new(item.TradeId, false, "TRADE_CONCURRENCY_CONFLICT", exception.Message, null));
            }
            catch (EntityNotFoundException exception)
            {
                results.Add(new(item.TradeId, false, "NOT_FOUND", exception.Message, null));
            }
            catch (DomainValidationException exception)
            {
                results.Add(new(item.TradeId, false, "VALIDATION_FAILED", exception.Message, null));
            }
        }
        return new(results);
    }

    private void AddLifecycleAudit(Trade trade, Guid userId, TradeChangeType type,
        string previous, string current, string? reason) =>
        dbContext.AddTradeAudit(new TradeChangeAudit(trade.Id, trade.TradingAccountId, userId, type,
            TradeMutationSupport.Json(ReviewStatusField),
            TradeMutationSupport.Json(new { reviewStatus = previous }),
            TradeMutationSupport.Json(new { reviewStatus = current }), reason, clock.UtcNow));

    private async Task<Trade> FindAsync(Guid id, Guid userId, CancellationToken token) =>
        await dbContext.FindTradeAsync(id, userId, true, token)
        ?? throw new EntityNotFoundException("Trade", id);

    private Guid UserId() => TradeMutationSupport.RequiredUser(currentUser);

    private static bool SynchronizeTags(Trade trade, IReadOnlyCollection<Tag> tags, DateTimeOffset now)
    {
        var wanted = tags.Select(value => value.Id).ToHashSet();
        var changed = false;
        foreach (var existing in trade.TradeTags.Where(value => !wanted.Contains(value.TagId)).ToArray())
        {
            trade.RemoveTag(existing.TagId); changed = true;
        }
        foreach (var tag in tags.Where(value => trade.TradeTags.All(existing => existing.TagId != value.Id)))
        {
            trade.AddTag(new TradeTag(trade.Id, tag.Id, now)); changed = true;
        }
        return changed;
    }

    private static bool SynchronizeMistakes(Trade trade,
        IReadOnlyCollection<TradeMistakeAssignmentCommand> items, DateTimeOffset now)
    {
        var wanted = items.Select(value => value.TradingMistakeId).ToHashSet();
        var changed = false;
        foreach (var existing in trade.TradeMistakes.Where(value => !wanted.Contains(value.TradingMistakeId)).ToArray())
        {
            trade.RemoveMistake(existing.TradingMistakeId); changed = true;
        }
        foreach (var item in items)
        {
            var existing = trade.TradeMistakes.SingleOrDefault(value => value.TradingMistakeId == item.TradingMistakeId);
            if (existing is null)
            {
                trade.AddMistake(new TradeMistake(trade.Id, item.TradingMistakeId, item.Severity, item.Notes, now));
                changed = true;
            }
            else if (existing.Severity != item.Severity || existing.Notes != Normalize(item.Notes))
            {
                existing.Update(item.Severity, item.Notes, now); changed = true;
            }
        }
        return changed;
    }

    private static SortedDictionary<string, string?> Snapshot(Trade trade) => new(StringComparer.Ordinal)
    {
        ["tradingSetupId"] = trade.TradingSetupId?.ToString("D"), ["setupName"] = trade.SetupName,
        ["session"] = trade.Session.ToString(), ["higherTimeframeBias"] = trade.HigherTimeframeBias.ToString(),
        ["followedTradingPlan"] = trade.FollowedTradingPlan.ToString(), ["plannedRiskAmount"] = trade.PlannedRiskAmount?.ToString(System.Globalization.CultureInfo.InvariantCulture),
        ["initialStopPrice"] = trade.InitialStopPrice?.ToString(System.Globalization.CultureInfo.InvariantCulture),
        ["plannedTargetPrice"] = trade.PlannedTargetPrice?.ToString(System.Globalization.CultureInfo.InvariantCulture),
        ["notes"] = trade.Notes, ["classificationNotes"] = trade.ClassificationNotes,
        ["reviewStatus"] = trade.ReviewStatus.ToString(),
        ["tags"] = string.Join('|', trade.TradeTags.Select(value => value.TagId).Order()),
        ["mistakes"] = string.Join('|', trade.TradeMistakes.OrderBy(value => value.TradingMistakeId)
            .Select(value => $"{value.TradingMistakeId:D}:{value.Severity}:{value.Notes}")),
    };

    private static SortedDictionary<string, string?> Select(SortedDictionary<string, string?> source, IEnumerable<string> fields) =>
        new(fields.ToDictionary(field => field, field => source[field]), StringComparer.Ordinal);
    private static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static bool IsWeeklyInputField(string value) => value != "reviewStatus";
    private static void ValidateText(string? value, int max, string label)
    {
        if (value?.Trim().Length > max) throw new DomainValidationException($"{label} cannot exceed {max} characters.");
    }
}
