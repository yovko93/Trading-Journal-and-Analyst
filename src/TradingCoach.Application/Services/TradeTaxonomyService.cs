using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Exceptions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Entities;
using TradingCoach.Domain.Exceptions;

namespace TradingCoach.Application.Services;

internal sealed class TradeTaxonomyService(ITradingCoachDbContext dbContext, ICurrentUser currentUser, IClock clock)
    : ITradeTaxonomyService
{
    public async Task<IReadOnlyList<TradeSetupModel>> ListSetupsAsync(bool includeArchived, CancellationToken token) =>
        (await dbContext.ListTradingSetupsAsync(UserId(), includeArchived, token)).Select(Map).ToArray();

    public async Task<TradeSetupModel?> GetSetupAsync(Guid id, CancellationToken token) =>
        MapOrNull(await dbContext.FindTradingSetupAsync(id, UserId(), token));

    public async Task<TradeSetupModel> SaveSetupAsync(SaveTradingSetupCommand command, CancellationToken token)
    {
        EnsureUniqueName(command.Name, (await dbContext.ListTradingSetupsAsync(UserId(), true, token))
            .Where(value => value.Id != command.Id).Select(value => value.NormalizedName));
        TradingSetup value;
        if (command.Id is null)
        {
            value = new TradingSetup(UserId(), command.Name, command.Description, command.EntryModel,
                command.ConfirmationRules, command.InvalidationRules, command.TargetingRules, clock.UtcNow);
            dbContext.AddTradingSetup(value);
        }
        else
        {
            value = await dbContext.FindTradingSetupAsync(command.Id.Value, UserId(), token)
                ?? throw new EntityNotFoundException("TradingSetup", command.Id.Value);
            value.Update(command.Name, command.Description, command.EntryModel, command.ConfirmationRules,
                command.InvalidationRules, command.TargetingRules, clock.UtcNow);
        }
        await dbContext.SaveChangesAsync(token);
        return Map(value);
    }

    public async Task<TradeSetupModel> SetSetupArchivedAsync(Guid id, bool archived, CancellationToken token)
    {
        var value = await dbContext.FindTradingSetupAsync(id, UserId(), token)
            ?? throw new EntityNotFoundException("TradingSetup", id);
        if (archived) value.Archive(clock.UtcNow); else value.Reactivate(clock.UtcNow);
        await dbContext.SaveChangesAsync(token);
        return Map(value);
    }

    public async Task<IReadOnlyList<TradeMistakeDefinitionModel>> ListMistakesAsync(bool includeArchived, CancellationToken token) =>
        (await dbContext.ListTradingMistakesAsync(UserId(), includeArchived, token)).Select(Map).ToArray();

    public async Task<TradeMistakeDefinitionModel?> GetMistakeAsync(Guid id, CancellationToken token) =>
        MapOrNull(await dbContext.FindTradingMistakeAsync(id, UserId(), token));

    public async Task<TradeMistakeDefinitionModel> SaveMistakeAsync(SaveTradingMistakeCommand command, CancellationToken token)
    {
        EnsureUniqueName(command.Name, (await dbContext.ListTradingMistakesAsync(UserId(), true, token))
            .Where(value => value.Id != command.Id).Select(value => value.NormalizedName));
        TradingMistake value;
        if (command.Id is null)
        {
            value = new TradingMistake(UserId(), command.Name, command.Description, command.Category,
                command.DefaultSeverity, clock.UtcNow);
            dbContext.AddTradingMistake(value);
        }
        else
        {
            value = await dbContext.FindTradingMistakeAsync(command.Id.Value, UserId(), token)
                ?? throw new EntityNotFoundException("TradingMistake", command.Id.Value);
            value.Update(command.Name, command.Description, command.Category, command.DefaultSeverity, clock.UtcNow);
        }
        await dbContext.SaveChangesAsync(token);
        return Map(value);
    }

    public async Task<TradeMistakeDefinitionModel> SetMistakeArchivedAsync(Guid id, bool archived, CancellationToken token)
    {
        var value = await dbContext.FindTradingMistakeAsync(id, UserId(), token)
            ?? throw new EntityNotFoundException("TradingMistake", id);
        if (archived) value.Archive(clock.UtcNow); else value.Reactivate(clock.UtcNow);
        await dbContext.SaveChangesAsync(token);
        return Map(value);
    }

    public async Task<IReadOnlyList<TradeTagModel>> ListTagsAsync(bool includeArchived, CancellationToken token) =>
        (await dbContext.ListTagsAsync(UserId(), includeArchived, token)).Select(Map).ToArray();

    public async Task<TradeTagModel?> GetTagAsync(Guid id, CancellationToken token) =>
        MapOrNull(await dbContext.FindTagAsync(id, UserId(), token));

    public async Task<TradeTagModel> SaveTagAsync(SaveTagCommand command, CancellationToken token)
    {
        EnsureUniqueName(command.Name, (await dbContext.ListTagsAsync(UserId(), true, token))
            .Where(value => value.Id != command.Id).Select(value => value.NormalizedName));
        Tag value;
        if (command.Id is null)
        {
            value = new Tag(UserId(), command.Name, command.Description, clock.UtcNow);
            dbContext.AddTag(value);
        }
        else
        {
            value = await dbContext.FindTagAsync(command.Id.Value, UserId(), token)
                ?? throw new EntityNotFoundException("Tag", command.Id.Value);
            value.Update(command.Name, command.Description, clock.UtcNow);
        }
        await dbContext.SaveChangesAsync(token);
        return Map(value);
    }

    public async Task<TradeTagModel> SetTagArchivedAsync(Guid id, bool archived, CancellationToken token)
    {
        var value = await dbContext.FindTagAsync(id, UserId(), token)
            ?? throw new EntityNotFoundException("Tag", id);
        if (archived) value.Archive(clock.UtcNow); else value.Reactivate(clock.UtcNow);
        await dbContext.SaveChangesAsync(token);
        return Map(value);
    }

    private Guid UserId() => TradeMutationSupport.RequiredUser(currentUser);
    private static void EnsureUniqueName(string name, IEnumerable<string> existing)
    {
        var normalized = string.IsNullOrWhiteSpace(name) ? string.Empty : name.Trim().ToUpperInvariant();
        if (existing.Contains(normalized, StringComparer.Ordinal))
            throw new DomainValidationException("A definition with that name already exists.");
    }
    private static TradeSetupModel Map(TradingSetup value) => new(value.Id, value.Name, value.Description,
        value.EntryModel, value.ConfirmationRules, value.InvalidationRules, value.TargetingRules,
        value.IsActive, value.IsArchived, value.Trades.Count, value.CreatedAt, value.UpdatedAt);
    private static TradeSetupModel? MapOrNull(TradingSetup? value) => value is null ? null : Map(value);
    private static TradeMistakeDefinitionModel Map(TradingMistake value) => new(value.Id, value.Name,
        value.Description, value.Category, value.DefaultSeverity, value.IsActive, value.IsArchived,
        value.TradeMistakes.Count, value.CreatedAt, value.UpdatedAt);
    private static TradeMistakeDefinitionModel? MapOrNull(TradingMistake? value) => value is null ? null : Map(value);
    private static TradeTagModel Map(Tag value) => new(value.Id, value.Name, value.Description,
        value.IsActive, value.IsArchived, value.TradeTags.Count);
    private static TradeTagModel? MapOrNull(Tag? value) => value is null ? null : Map(value);
}
