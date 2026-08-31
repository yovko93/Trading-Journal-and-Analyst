using System.Security.Cryptography;
using System.Text;
using TradingCoach.Application.Models;
using TradingCoach.Application.Services;

namespace TradingCoach.Infrastructure.MarketData;

public interface IDatabentoRawAuthenticator
{
    Task<string> AuthenticateAsync(Stream stream, CancellationToken cancellationToken);
}

internal sealed class DatabentoRawAuthenticator(
    DatabentoLiveSettings providerSettings,
    LiveMarketDataRuntimeSettings runtimeSettings) : IDatabentoRawAuthenticator
{
    public async Task<string> AuthenticateAsync(Stream stream, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(providerSettings.ApiKey) || providerSettings.ApiKey.Length < 5)
            throw new LiveMarketDataException("LIVE_AUTH_NOT_CONFIGURED",
                "The Databento Live API key is not configured.", false);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(runtimeSettings.AuthenticationTimeout);
        try
        {
            var greeting = Parse(await ReadControlLineAsync(stream, timeout.Token));
            if (!greeting.TryGetValue("lsg_version", out var gatewayVersion)
                || string.IsNullOrWhiteSpace(gatewayVersion))
                throw Protocol("The live gateway greeting is malformed.");
            var challenge = Parse(await ReadControlLineAsync(stream, timeout.Token));
            if (!challenge.TryGetValue("cram", out var cram) || string.IsNullOrWhiteSpace(cram)
                || cram.Length > 1_024)
                throw Protocol("The live gateway authentication challenge is malformed.");

            var response = DeriveResponse(cram, providerSettings.ApiKey);
            var request = $"auth={response}|dataset={runtimeSettings.Dataset}|encoding=dbn|ts_out={(runtimeSettings.TsOutEnabled ? 1 : 0)}|heartbeat_interval_s={(int)runtimeSettings.HeartbeatInterval.TotalSeconds}|slow_reader_behavior=disconnect\n";
            await stream.WriteAsync(Encoding.ASCII.GetBytes(request), timeout.Token);
            await stream.FlushAsync(timeout.Token);

            var result = Parse(await ReadControlLineAsync(stream, timeout.Token));
            if (!result.TryGetValue("success", out var success) || success != "1")
                throw new LiveMarketDataException("LIVE_AUTH_FAILED",
                    "Databento rejected the configured live credentials or entitlement.", false);
            if (!result.TryGetValue("session_id", out var sessionId) || string.IsNullOrWhiteSpace(sessionId))
                throw Protocol("The live gateway did not return a session identifier.");
            return sessionId;
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new LiveMarketDataException("LIVE_AUTH_TIMEOUT",
                "Databento live authentication timed out.", false, exception);
        }
    }

    internal static string DeriveResponse(string challenge, string apiKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(challenge);
        ArgumentException.ThrowIfNullOrWhiteSpace(apiKey);
        if (apiKey.Length < 5) throw new ArgumentException("The API key is too short.", nameof(apiKey));
        var digest = SHA256.HashData(Encoding.UTF8.GetBytes($"{challenge}|{apiKey}"));
        return $"{Convert.ToHexStringLower(digest)}-{apiKey[^5..]}";
    }

    internal static IReadOnlyDictionary<string, string> Parse(string line)
    {
        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var part in line.Split('|', StringSplitOptions.RemoveEmptyEntries))
        {
            var equals = part.IndexOf('=');
            if (equals <= 0 || equals == part.Length - 1) throw Protocol("A live gateway control message is malformed.");
            fields[part[..equals]] = part[(equals + 1)..];
        }
        return fields;
    }

    private static async Task<string> ReadControlLineAsync(Stream stream, CancellationToken token)
    {
        var bytes = new List<byte>(128);
        var single = new byte[1];
        while (bytes.Count <= 65_536)
        {
            var read = await stream.ReadAsync(single, token);
            if (read == 0) throw new LiveMarketDataException("LIVE_GATEWAY_CLOSED",
                "The live gateway closed during authentication.", true);
            if (single[0] == (byte)'\n') return Encoding.ASCII.GetString(bytes.ToArray()).TrimEnd('\r');
            bytes.Add(single[0]);
        }
        throw Protocol("A live gateway control message exceeded its maximum length.");
    }

    private static LiveMarketDataException Protocol(string message) =>
        new("LIVE_PROTOCOL_VIOLATION", message, false);
}
