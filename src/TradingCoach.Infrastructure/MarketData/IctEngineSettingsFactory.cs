using Microsoft.Extensions.Configuration;
using TradingCoach.Application.Models;

namespace TradingCoach.Infrastructure.MarketData;

internal static class IctEngineSettingsFactory
{
    public static IctEngineConfiguration Create(IConfiguration configuration)
    {
        var section = configuration.GetSection("IctEngine");
        var value = new IctEngineConfiguration
        {
            Version = section["Version"] ?? IctEngineConfiguration.CurrentVersion,
            SwingLeftBars = Get(section, "SwingLeftBars", 2), SwingRightBars = Get(section, "SwingRightBars", 2),
            AtrPeriod = Get(section, "AtrPeriod", 14),
            DisplacementBodyAtrMultiplier = Get(section, "DisplacementBodyAtrMultiplier", 1.0m),
            DisplacementRangeAtrMultiplier = Get(section, "DisplacementRangeAtrMultiplier", 1.2m),
            BullishCloseLocationMinimum = Get(section, "BullishCloseLocationMinimum", 0.70m),
            BearishCloseLocationMaximum = Get(section, "BearishCloseLocationMaximum", 0.30m),
            LiquidityToleranceTicks = Get(section, "LiquidityToleranceTicks", 2),
            SweepMinimumTicks = Get(section, "SweepMinimumTicks", 1),
            SweepConfirmationBars = Get(section, "SweepConfirmationBars", 1),
            MinimumFvgTicks = Get(section, "MinimumFvgTicks", 1),
            InverseFvgConfirmationTicks = Get(section, "InverseFvgConfirmationTicks", 0),
            OrderBlockLookbackBars = Get(section, "OrderBlockLookbackBars", 8),
            SmtTimeToleranceMinutes = Get(section, "SmtTimeToleranceMinutes", 5),
            ReferenceOpenToleranceMinutes = Get(section, "ReferenceOpenToleranceMinutes", 1),
            EquilibriumToleranceFraction = Get(section, "EquilibriumToleranceFraction", 0.01m),
            OteRetracementMin = Get(section, "OteRetracementMin", 0.62m),
            OteRetracementMax = Get(section, "OteRetracementMax", 0.79m),
            OteReference = Get(section, "OteReference", 0.705m),
            MinimumScenarioScore = Get(section, "MinimumScenarioScore", 8),
            ScenarioExpiryBars = Get(section, "ScenarioExpiryBars", 24),
            MaximumBarsPerAnalysis = Get(section, "MaximumBarsPerAnalysis", 100_000),
            MaximumQueryPageSize = Get(section, "MaximumQueryPageSize", 200),
            WorkerPollInterval = TimeSpan.FromSeconds(Get(section, "WorkerPollIntervalSeconds", 5)),
            WorkerLeaseDuration = TimeSpan.FromSeconds(Get(section, "WorkerLeaseDurationSeconds", 300)),
            MaxWorkerAttempts = Get(section, "MaxWorkerAttempts", 3),
        };
        value.Validate(); return value;
    }

    private static T Get<T>(IConfiguration section, string name, T fallback) where T : struct =>
        section.GetValue<T?>(name) ?? fallback;
}
