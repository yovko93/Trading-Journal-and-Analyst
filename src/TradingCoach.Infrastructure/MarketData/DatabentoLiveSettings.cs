using Microsoft.Extensions.Configuration;
using TradingCoach.Application.Models;

namespace TradingCoach.Infrastructure.MarketData;

public sealed class DatabentoLiveSettings
{
    public string ApiKey { get; init; } = string.Empty;
    public string Host { get; init; } = "glbx-mdp3.lsg.databento.com";
    public int Port { get; init; } = 13_000;
}

internal static class DatabentoLiveSettingsFactory
{
    public static (LiveMarketDataRuntimeSettings Runtime, DatabentoLiveSettings Provider) Create(
        IConfiguration configuration)
    {
        var section = configuration.GetSection("MarketData:Live");
        var provider = section.GetSection("Databento");
        var dataset = provider.GetValue("Dataset", "GLBX.MDP3")!;
        var runtime = new LiveMarketDataRuntimeSettings
        {
            Enabled = section.GetValue("Enabled", false),
            Provider = section.GetValue("Provider", "Databento")!,
            Dataset = dataset,
            Schema = "trades",
            ParentSymbols = ["NQ.FUT", "ES.FUT", "YM.FUT"],
            HeartbeatInterval = Seconds(provider, "HeartbeatIntervalSeconds", 10, 5, 1_800),
            HeartbeatTimeoutMultiplier = Bounded(provider.GetValue("HeartbeatTimeoutMultiplier", 3), 2, 10),
            ConnectionTimeout = Seconds(provider, "ConnectionTimeoutSeconds", 15, 1, 120),
            AuthenticationTimeout = Seconds(provider, "AuthenticationTimeoutSeconds", 15, 1, 120),
            ReconnectEnabled = provider.GetSection("Reconnect").GetValue("Enabled", true),
            InitialReconnectDelay = Seconds(provider.GetSection("Reconnect"), "InitialDelaySeconds", 1, 1, 60),
            MaximumReconnectDelay = Seconds(provider.GetSection("Reconnect"), "MaximumDelaySeconds", 30, 1, 300),
            MaximumConsecutiveReconnectAttempts = Bounded(
                provider.GetSection("Reconnect").GetValue("MaximumConsecutiveAttempts", 20), 1, 100),
            ReplayRecoveryEnabled = provider.GetSection("ReplayRecovery").GetValue("Enabled", true),
            MaximumReplayAge = TimeSpan.FromHours(Bounded(
                provider.GetSection("ReplayRecovery").GetValue("MaximumReplayAgeHours", 24), 1, 24)),
            TsOutEnabled = provider.GetValue("TsOutEnabled", true),
            CursorFlushInterval = Milliseconds(section, "CursorFlushIntervalMs", 1_000, 100, 60_000),
            CursorFlushRecordCount = Bounded(section.GetValue("CursorFlushRecordCount", 1_000), 1, 100_000),
            AllowedLateTrade = Milliseconds(section, "AllowedLateTradeMilliseconds", 1_000, 0, 30_000),
            LateCorrectionWindow = Milliseconds(section, "LateCorrectionWindowMilliseconds", 300_000, 1_000, 3_600_000),
            OutOfOrderTolerance = Milliseconds(section, "OutOfOrderToleranceMilliseconds", 250, 0, 10_000),
            MaximumReorderRecords = Bounded(section.GetValue("MaximumReorderRecords", 10_000), 100, 1_000_000),
            ChannelCapacity = Bounded(section.GetValue("ChannelCapacity", 16_384), 100, 1_000_000),
            MaximumRecordBytes = Bounded(section.GetValue("MaximumRecordBytes", 4_096), 320, 65_536),
            MaximumUnknownInstrumentRecords = Bounded(
                section.GetValue("MaximumUnknownInstrumentRecords", 1_000), 1, 100_000),
            UnknownInstrumentTimeout = Seconds(section, "UnknownInstrumentTimeoutSeconds", 10, 1, 300),
            FreshEventThreshold = Milliseconds(section, "FreshEventThresholdMs", 2_000, 100, 60_000),
            WarningEventThreshold = Milliseconds(section, "WarningEventThresholdMs", 5_000, 100, 120_000),
            CriticalEventThreshold = Milliseconds(section, "CriticalEventThresholdMs", 15_000, 100, 300_000),
            LeaseDuration = Seconds(section, "LeaseDurationSeconds", 30, 10, 300),
            LeaseHeartbeatInterval = Seconds(section, "LeaseHeartbeatSeconds", 10, 1, 120),
            StandbyPollInterval = Seconds(section, "StandbyPollSeconds", 5, 1, 60),
            DiagnosticFlushInterval = Seconds(section, "DiagnosticFlushSeconds", 5, 1, 60),
            LatencyWindowSize = Bounded(section.GetValue("LatencyWindowSize", 2_048), 100, 100_000),
            IncrementalIctLookbackBars = Bounded(section.GetValue("IncrementalIctLookbackBars", 10_000), 100, 100_000),
        };
        if (runtime.WarningEventThreshold < runtime.FreshEventThreshold
            || runtime.CriticalEventThreshold < runtime.WarningEventThreshold)
            throw new InvalidOperationException("Live market-data freshness thresholds must be ordered.");
        if (runtime.MaximumReconnectDelay < runtime.InitialReconnectDelay)
            throw new InvalidOperationException("The maximum reconnect delay must not be shorter than the initial delay.");

        var settings = new DatabentoLiveSettings
        {
            ApiKey = provider["ApiKey"] ?? configuration["DATABENTO_API_KEY"] ?? string.Empty,
            Host = provider.GetValue("Host", DatasetHost(dataset))!,
            Port = Bounded(provider.GetValue("Port", 13_000), 1, 65_535),
        };
        return (runtime, settings);
    }

    private static string DatasetHost(string dataset) =>
        $"{dataset.ToLowerInvariant().Replace('.', '-')}.lsg.databento.com";
    private static TimeSpan Seconds(IConfiguration section, string key, int fallback, int min, int max) =>
        TimeSpan.FromSeconds(Bounded(section.GetValue(key, fallback), min, max));
    private static TimeSpan Milliseconds(IConfiguration section, string key, int fallback, int min, int max) =>
        TimeSpan.FromMilliseconds(Bounded(section.GetValue(key, fallback), min, max));
    private static int Bounded(int value, int minimum, int maximum) => Math.Clamp(value, minimum, maximum);
}
