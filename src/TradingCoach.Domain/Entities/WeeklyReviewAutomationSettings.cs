using TradingCoach.Domain.Common;
using TradingCoach.Domain.Enums;
using TradingCoach.Domain.Exceptions;

namespace TradingCoach.Domain.Entities;

public sealed class WeeklyReviewAutomationSettings
{
    private readonly List<WeeklyReviewAutomationAccount> _accounts = [];

    private WeeklyReviewAutomationSettings() { }

    public WeeklyReviewAutomationSettings(Guid userId, DateTimeOffset createdAt)
    {
        Id = Guid.NewGuid();
        UserId = Guard.NotEmpty(userId, nameof(userId));
        TimeZoneId = "America/New_York";
        RunDay = DayOfWeek.Monday;
        RunTimeLocal = new(8, 0);
        GenerateStatistics = true;
        GenerateAiAnalysis = true;
        AiOutputLanguage = WeeklyReviewAiOutputLanguage.Bulgarian;
        IncludeTradeNotes = true;
        IncludeJournalExcerpts = true;
        IncludeMistakeNotes = true;
        SendInAppNotification = true;
        MaxAutomaticAiAnalysesPerDay = 3;
        CreatedAt = Guard.Utc(createdAt);
        UpdatedAt = CreatedAt;
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public bool IsEnabled { get; private set; }
    public string TimeZoneId { get; private set; } = string.Empty;
    public DayOfWeek RunDay { get; private set; }
    public TimeOnly RunTimeLocal { get; private set; }
    public bool GenerateStatistics { get; private set; }
    public bool GenerateAiAnalysis { get; private set; }
    public WeeklyReviewAiOutputLanguage AiOutputLanguage { get; private set; }
    public bool IncludeTradeNotes { get; private set; }
    public bool IncludeJournalExcerpts { get; private set; }
    public bool IncludeSetupDescriptions { get; private set; }
    public bool IncludeMistakeNotes { get; private set; }
    public bool SendInAppNotification { get; private set; }
    public bool SendEmailNotification { get; private set; }
    public bool MonthlyAiBudgetEnabled { get; private set; }
    public decimal? MonthlyAiBudgetUsd { get; private set; }
    public int MaxAutomaticAiAnalysesPerDay { get; private set; }
    public DateTimeOffset? LastScheduledAt { get; private set; }
    public DateTimeOffset? LastSuccessfulRunAt { get; private set; }
    public DateTimeOffset? LastFailedRunAt { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public IReadOnlyCollection<WeeklyReviewAutomationAccount> Accounts => _accounts;

    public void Update(bool isEnabled, string timeZoneId, DayOfWeek runDay, TimeOnly runTimeLocal,
        bool generateStatistics, bool generateAiAnalysis, WeeklyReviewAiOutputLanguage aiOutputLanguage,
        bool includeTradeNotes, bool includeJournalExcerpts, bool includeSetupDescriptions,
        bool includeMistakeNotes, bool sendInAppNotification, bool sendEmailNotification,
        bool monthlyAiBudgetEnabled, decimal? monthlyAiBudgetUsd, int maxAutomaticAiAnalysesPerDay,
        DateTimeOffset updatedAt)
    {
        if (!Enum.IsDefined(runDay)) throw new DomainValidationException("RunDay is invalid.");
        if (monthlyAiBudgetUsd is <= 0m)
            throw new DomainValidationException("MonthlyAiBudgetUsd must be greater than zero.");
        if (maxAutomaticAiAnalysesPerDay is < 1 or > 20)
            throw new DomainValidationException("MaxAutomaticAiAnalysesPerDay must be between 1 and 20.");
        IsEnabled = isEnabled;
        TimeZoneId = Guard.Required(timeZoneId, nameof(timeZoneId));
        RunDay = runDay;
        RunTimeLocal = runTimeLocal;
        GenerateStatistics = generateStatistics;
        GenerateAiAnalysis = generateAiAnalysis;
        AiOutputLanguage = Guard.Defined(aiOutputLanguage, nameof(aiOutputLanguage));
        IncludeTradeNotes = includeTradeNotes;
        IncludeJournalExcerpts = includeJournalExcerpts;
        IncludeSetupDescriptions = includeSetupDescriptions;
        IncludeMistakeNotes = includeMistakeNotes;
        SendInAppNotification = sendInAppNotification;
        SendEmailNotification = sendEmailNotification;
        MonthlyAiBudgetEnabled = monthlyAiBudgetEnabled;
        MonthlyAiBudgetUsd = monthlyAiBudgetUsd;
        MaxAutomaticAiAnalysesPerDay = maxAutomaticAiAnalysesPerDay;
        UpdatedAt = Guard.Utc(updatedAt);
    }

    public void ReplaceAccounts(IEnumerable<Guid> tradingAccountIds, DateTimeOffset updatedAt)
    {
        var ids = tradingAccountIds.Distinct().Order().ToArray();
        _accounts.RemoveAll(value => !ids.Contains(value.TradingAccountId));
        foreach (var id in ids.Where(id => _accounts.All(value => value.TradingAccountId != id)))
            _accounts.Add(new(Id, id, true));
        UpdatedAt = Guard.Utc(updatedAt);
    }

    public void RecordScheduled(DateTimeOffset value) { LastScheduledAt = Guard.Utc(value); UpdatedAt = LastScheduledAt.Value; }
    public void RecordSuccess(DateTimeOffset value) { LastSuccessfulRunAt = Guard.Utc(value); UpdatedAt = LastSuccessfulRunAt.Value; }
    public void RecordFailure(DateTimeOffset value) { LastFailedRunAt = Guard.Utc(value); UpdatedAt = LastFailedRunAt.Value; }
}

public sealed class WeeklyReviewAutomationAccount
{
    private WeeklyReviewAutomationAccount() { }
    public WeeklyReviewAutomationAccount(Guid automationSettingsId, Guid tradingAccountId, bool isEnabled)
    {
        AutomationSettingsId = Guard.NotEmpty(automationSettingsId, nameof(automationSettingsId));
        TradingAccountId = Guard.NotEmpty(tradingAccountId, nameof(tradingAccountId));
        IsEnabled = isEnabled;
    }

    public Guid AutomationSettingsId { get; private set; }
    public WeeklyReviewAutomationSettings? AutomationSettings { get; private set; }
    public Guid TradingAccountId { get; private set; }
    public TradingAccount? TradingAccount { get; private set; }
    public bool IsEnabled { get; private set; }
}
