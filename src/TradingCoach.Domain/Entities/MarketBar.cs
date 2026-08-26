using TradingCoach.Domain.Common;
using TradingCoach.Domain.Enums;
using TradingCoach.Domain.Exceptions;

namespace TradingCoach.Domain.Entities;

public sealed class MarketBar
{
    private MarketBar() { }
    public MarketBar(Guid futuresProductId, Guid futuresContractId, MarketTimeframe timeframe,
        DateTimeOffset openTimeUtc, DateTimeOffset closeTimeUtc, decimal open, decimal high,
        decimal low, decimal close, decimal volume, string provider, string providerDataset,
        long? providerInstrumentId, MarketDataQualityStatus qualityStatus,
        Guid ingestionRunId, DateTimeOffset providerUpdatedAt, DateTimeOffset now)
    {
        if (closeTimeUtc <= openTimeUtc) throw new DomainValidationException("CloseTimeUtc must be after OpenTimeUtc.");
        Id = Guid.NewGuid(); FuturesProductId = Guard.NotEmpty(futuresProductId, nameof(futuresProductId));
        FuturesContractId = Guard.NotEmpty(futuresContractId, nameof(futuresContractId));
        Timeframe = Guard.Defined(timeframe, nameof(timeframe)); OpenTimeUtc = Guard.Utc(openTimeUtc);
        CloseTimeUtc = Guard.Utc(closeTimeUtc); Open = open; High = high; Low = low; Close = close;
        Volume = volume; Provider = Guard.Required(provider, nameof(provider));
        ProviderDataset = Guard.Required(providerDataset, nameof(providerDataset));
        ProviderInstrumentId = providerInstrumentId; QualityStatus = Guard.Defined(qualityStatus, nameof(qualityStatus));
        SourceIngestionRunId = Guard.NotEmpty(ingestionRunId, nameof(ingestionRunId));
        ProviderUpdatedAt = Guard.Utc(providerUpdatedAt); CreatedAt = UpdatedAt = Guard.Utc(now);
    }
    public Guid Id { get; private set; }
    public Guid FuturesProductId { get; private set; }
    public FuturesProduct? FuturesProduct { get; private set; }
    public Guid FuturesContractId { get; private set; }
    public FuturesContract? FuturesContract { get; private set; }
    public MarketTimeframe Timeframe { get; private set; }
    public DateTimeOffset OpenTimeUtc { get; private set; }
    public DateTimeOffset CloseTimeUtc { get; private set; }
    public decimal Open { get; private set; }
    public decimal High { get; private set; }
    public decimal Low { get; private set; }
    public decimal Close { get; private set; }
    public decimal Volume { get; private set; }
    public string Provider { get; private set; } = string.Empty;
    public string ProviderDataset { get; private set; } = string.Empty;
    public long? ProviderInstrumentId { get; private set; }
    public MarketDataQualityStatus QualityStatus { get; private set; }
    public Guid SourceIngestionRunId { get; private set; }
    public MarketDataIngestionRun? SourceIngestionRun { get; private set; }
    public DateTimeOffset ProviderUpdatedAt { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public bool HasSameValues(DateTimeOffset closeTimeUtc, decimal open, decimal high, decimal low,
        decimal close, decimal volume, MarketDataQualityStatus qualityStatus) =>
        CloseTimeUtc == closeTimeUtc.ToUniversalTime() && Open == open && High == high && Low == low
        && Close == close && Volume == volume && QualityStatus == qualityStatus;

    public void Revise(DateTimeOffset closeTimeUtc, decimal open, decimal high, decimal low, decimal close,
        decimal volume, MarketDataQualityStatus qualityStatus, Guid ingestionRunId,
        DateTimeOffset providerUpdatedAt, DateTimeOffset now)
    {
        if (closeTimeUtc <= OpenTimeUtc) throw new DomainValidationException("CloseTimeUtc must be after OpenTimeUtc.");
        CloseTimeUtc = Guard.Utc(closeTimeUtc); Open = open; High = high; Low = low; Close = close;
        Volume = volume; QualityStatus = Guard.Defined(qualityStatus, nameof(qualityStatus));
        SourceIngestionRunId = Guard.NotEmpty(ingestionRunId, nameof(ingestionRunId));
        ProviderUpdatedAt = Guard.Utc(providerUpdatedAt); UpdatedAt = Guard.Utc(now);
    }
}

public sealed class MarketBarRevision
{
    private MarketBarRevision() { }
    public MarketBarRevision(MarketBar bar, Guid ingestionRunId, DateTimeOffset now)
    {
        Id = Guid.NewGuid(); MarketBarId = bar.Id; IngestionRunId = ingestionRunId;
        PreviousOpen = bar.Open; PreviousHigh = bar.High; PreviousLow = bar.Low; PreviousClose = bar.Close;
        PreviousVolume = bar.Volume; PreviousQualityStatus = bar.QualityStatus; CreatedAt = Guard.Utc(now);
    }
    public Guid Id { get; private set; }
    public Guid MarketBarId { get; private set; }
    public MarketBar? MarketBar { get; private set; }
    public Guid IngestionRunId { get; private set; }
    public MarketDataIngestionRun? IngestionRun { get; private set; }
    public decimal PreviousOpen { get; private set; }
    public decimal PreviousHigh { get; private set; }
    public decimal PreviousLow { get; private set; }
    public decimal PreviousClose { get; private set; }
    public decimal PreviousVolume { get; private set; }
    public MarketDataQualityStatus PreviousQualityStatus { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
}
