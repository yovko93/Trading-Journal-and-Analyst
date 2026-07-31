namespace TradingCoach.Contracts.Enums;

public enum AccountType
{
    Personal,
    PropFirmChallenge,
    PropFirmEvaluation,
    Funded,
    Demo,
}

public enum TradeDirection
{
    Long,
    Short,
}

public enum TradeStatus
{
    Open,
    Closed,
    Cancelled,
}

public enum TradingSession
{
    Unknown,
    Asia,
    London,
    NewYorkAm,
    NewYorkLunch,
    NewYorkPm,
}

public enum MarketBias
{
    Unknown,
    Bullish,
    Bearish,
    Neutral,
}

public enum ExecutionSide
{
    Buy,
    Sell,
}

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

public enum JournalEntryType
{
    PreTrade,
    DuringTrade,
    PostTrade,
    General,
}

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
