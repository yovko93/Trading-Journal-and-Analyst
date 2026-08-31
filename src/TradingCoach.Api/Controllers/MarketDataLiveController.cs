using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Models;
using TradingCoach.Application.Services;
using TradingCoach.Contracts.MarketData;
using DomainTimeframe = TradingCoach.Domain.Enums.MarketTimeframe;

namespace TradingCoach.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/market-data/live")]
public sealed class MarketDataLiveController(ILiveMarketDataQueryService live) : ControllerBase
{
    [HttpGet("status")]
    public async Task<ActionResult<LiveMarketDataStatusResponse>> GetStatus(CancellationToken token) =>
        Ok(Map(await live.GetStatusAsync(token)));

    [HttpGet("bars")]
    public async Task<ActionResult<IReadOnlyList<MarketBarResponse>>> GetBars(
        [FromQuery] string symbol = "NQ", [FromQuery] string timeframe = "1m",
        [FromQuery] int count = 300, CancellationToken token = default) =>
        Ok((await live.GetRecentBarsAsync(symbol, ParseTimeframe(timeframe), count, token))
            .Select(MapBar).ToArray());

    [HttpGet("partial")]
    [HttpGet("partial-bars")]
    public ActionResult<IReadOnlyList<LivePartialBarResponse>> GetPartial(
        [FromQuery] string? symbol = null) => Ok(live.GetPartialBars(symbol)
        .Select(value => new LivePartialBarResponse(value.RootSymbol, value.ContractSymbol,
            value.OpenTimeUtc, value.CloseTimeUtc, value.Open, value.High, value.Low,
            value.Close, value.Volume, value.TradeCount)).ToArray());

    private static DomainTimeframe ParseTimeframe(string value) => value.Trim().ToLowerInvariant() switch
    {
        "1m" or "oneminute" or "60" => DomainTimeframe.OneMinute,
        "2m" or "twominutes" or "120" => DomainTimeframe.TwoMinutes,
        "5m" or "fiveminutes" or "300" => DomainTimeframe.FiveMinutes,
        "15m" or "fifteenminutes" or "900" => DomainTimeframe.FifteenMinutes,
        _ => throw new LiveMarketDataException("LIVE_TIMEFRAME_UNSUPPORTED",
            "Live bars support 1m, 2m, 5m, and 15m timeframes.", false),
    };

    private static MarketBarResponse MapBar(MarketBarDto value) => new(value.Id,
        value.RootSymbol, value.ContractSymbol, (MarketTimeframe)value.Timeframe,
        value.OpenTimeUtc, value.CloseTimeUtc, value.Open, value.High, value.Low,
        value.Close, value.Volume, (MarketDataQualityStatus)value.QualityStatus,
        value.AlignmentProfile, value.IsFirstBarAfterRoll, value.PreviousContractSymbol);

    private static LiveMarketDataStatusResponse Map(LiveMarketDataStatusModel value) => new(
        value.Enabled, value.Provider, value.Dataset, value.LeaderInstanceId,
        value.ConnectionState.ToString(), value.RecoveryMode.ToString(),
        value.Session is null ? null : MapSession(value.Session),
        value.Instruments.Select(item => new LiveInstrumentStatusResponse(item.RootSymbol,
            item.ContractSymbol, item.ProviderInstrumentId, MapFreshness(item.Freshness),
            item.CursorTimestamp?.Value, item.CursorRecordsAtTimestamp, item.LastSequence,
            new(item.EventToLocal.P50Ms, item.EventToLocal.P95Ms, item.EventToLocal.P99Ms),
            new(item.GatewayToLocal.P50Ms, item.GatewayToLocal.P95Ms, item.GatewayToLocal.P99Ms),
            item.IsSmtReady, item.Warnings)).ToArray(),
        new(value.Throughput.RecordsPerSecond, value.Throughput.AcceptedPerSecond,
            value.Throughput.DuplicatesPerSecond, value.Throughput.RejectedPerSecond,
            value.Throughput.CandleFinalizationsPerSecond, value.Throughput.ChannelDepth,
            value.Throughput.IctProcessingDurationMs), value.UnresolvedGapCount,
        value.ProviderCostEstimate, value.RecentSessions.Select(MapSession).ToArray());

    internal static LiveFreshnessResponse MapFreshness(LiveMarketFreshness value) => new(
        value.Status.ToString(), value.IsFresh, value.FreshnessReason,
        value.LastProviderEventUtc, value.LastProviderReceiveUtc, value.LastGatewaySendUtc,
        value.LastLocalReceiveUtc, value.LastFinalizedBarUtc, value.EventAgeMs,
        value.ReceiveAgeMs, value.BarAgeMs);

    private static LiveSessionResponse MapSession(LiveConnectionSessionModel value) => new(
        value.Id, value.ProviderSessionId, value.State.ToString(), value.StartedAt,
        value.AuthenticatedAt, value.LiveAt, value.LastRecordReceivedAt,
        value.LastHeartbeatReceivedAt, value.EndedAt, value.ReconnectCount,
        value.RecoveryCount, value.RecordsReceived, value.RecordsAccepted,
        value.RecordsDeduplicated, value.RecordsRejected, value.ErrorCode,
        value.SafeFailureReason);
}
