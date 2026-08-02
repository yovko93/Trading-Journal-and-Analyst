using System.Text.Json.Serialization;

namespace TradingCoach.Contracts.Enums;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum AccountType
{
    Personal,
    PropFirmChallenge,
    PropFirmEvaluation,
    Funded,
    Demo,
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum TradeDirection
{
    Long,
    Short,
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum TradeStatus
{
    Open,
    Closed,
    Cancelled,
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum TradingSession
{
    Unknown,
    Asia,
    London,
    NewYorkAm,
    NewYorkLunch,
    NewYorkPm,
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum MarketBias
{
    Unknown,
    Bullish,
    Bearish,
    Neutral,
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ExecutionSide
{
    Buy,
    Sell,
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ExecutionType
{
    Entry,
    Exit,
    StopLoss,
    TakeProfit,
    ScaleIn,
    ScaleOut,
    Unknown,
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum JournalEntryType
{
    PreTrade,
    DuringTrade,
    PostTrade,
    General,
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum TraderEmotion
{
    Neutral,
    Calm,
    Confident,
    Fearful,
    Anxious,
    Impatient,
    Fomo,
    Revenge,
    Greedy,
    Frustrated,
    Overconfident,
    Tired,
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ImportSource
{
    TradovateCsv,
    NinjaTraderCsv,
    InteractiveBrokersCsv,
    Manual,
    Unknown,
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ImportStatus
{
    Pending,
    Processing,
    Completed,
    CompletedWithErrors,
    Failed,
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ImportedExecutionStatus
{
    Parsed,
    Duplicate,
    Grouped,
    Skipped,
    Failed,
}
