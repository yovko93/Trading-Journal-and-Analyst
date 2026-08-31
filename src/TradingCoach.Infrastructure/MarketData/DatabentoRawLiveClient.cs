using System.IO.Pipelines;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Text;
using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Models;
using TradingCoach.Application.Services;

namespace TradingCoach.Infrastructure.MarketData;

public sealed class DatabentoRawLiveClient(
    DatabentoLiveSettings providerSettings,
    LiveMarketDataRuntimeSettings runtimeSettings,
    IDatabentoRawAuthenticator authenticator,
    IClock clock) : ILiveRawMarketDataClient
{
    public string ProviderName => "Databento";

    public async Task<ILiveGatewayConnection> ConnectAsync(
        LiveMarketSubscription subscription, CancellationToken cancellationToken)
    {
        EnsureConfigured(subscription);
        var client = new TcpClient();
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(runtimeSettings.ConnectionTimeout);
            try { await client.ConnectAsync(providerSettings.Host, providerSettings.Port, timeout.Token); }
            catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
            {
                throw new LiveMarketDataException("LIVE_CONNECTION_TIMEOUT",
                    "The Databento live gateway connection timed out.", true, exception);
            }
            var stream = client.GetStream();
            var sessionId = await authenticator.AuthenticateAsync(stream, cancellationToken);
            var symbols = string.Join(',', subscription.RootSymbols.Select(NormalizeParent));
            var request = $"schema=trades|stype_in=parent|symbols={symbols}";
            if (subscription.Start is not null) request += $"|start={subscription.Start.Value.Value}";
            await WriteControlAsync(stream, request + "\n", cancellationToken);
            await WriteControlAsync(stream, "start_session=1\n", cancellationToken);
            var reader = PipeReader.Create(stream, new StreamPipeReaderOptions(leaveOpen: true));
            var metadata = await DatabentoDbnDecoder.ReadMetadataAsync(reader, cancellationToken);
            if (!metadata.Dataset.Equals(subscription.Dataset, StringComparison.Ordinal))
                throw new LiveMarketDataException("LIVE_DATASET_MISMATCH",
                    "The live gateway returned an unexpected dataset.", false);
            return new Connection(client, stream, reader, clock, runtimeSettings,
                new(sessionId, metadata.Version, metadata.Dataset, subscription.Start is not null));
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    private void EnsureConfigured(LiveMarketSubscription subscription)
    {
        if (!runtimeSettings.Enabled)
            throw new LiveMarketDataException("LIVE_MARKET_DATA_DISABLED",
                "Live market-data ingestion is disabled.", false);
        if (string.IsNullOrWhiteSpace(providerSettings.ApiKey))
            throw new LiveMarketDataException("LIVE_AUTH_NOT_CONFIGURED",
                "The Databento Live API key is not configured.", false);
        if (!subscription.Dataset.Equals(runtimeSettings.Dataset, StringComparison.Ordinal)
            || !subscription.Schema.Equals("trades", StringComparison.Ordinal)
            || !subscription.InputSymbology.Equals("parent", StringComparison.Ordinal))
            throw new LiveMarketDataException("LIVE_SUBSCRIPTION_INVALID",
                "Only the configured parent-symbol trades subscription is supported.", false);
        var exact = subscription.RootSymbols.Select(NormalizeParent)
            .Order(StringComparer.Ordinal).ToArray();
        if (!exact.SequenceEqual(new[] { "ES.FUT", "NQ.FUT", "YM.FUT" }, StringComparer.Ordinal))
            throw new LiveMarketDataException("LIVE_SUBSCRIPTION_INVALID",
                "The live adapter requires coordinated NQ.FUT, ES.FUT, and YM.FUT subscriptions.", false);
    }

    private static string NormalizeParent(string value)
    {
        var symbol = value.Trim().ToUpperInvariant();
        return symbol.EndsWith(".FUT", StringComparison.Ordinal) ? symbol : $"{symbol}.FUT";
    }

    private static async Task WriteControlAsync(
        Stream stream, string value, CancellationToken cancellationToken)
    {
        var bytes = Encoding.ASCII.GetBytes(value);
        await stream.WriteAsync(bytes, cancellationToken);
        await stream.FlushAsync(cancellationToken);
    }

    private sealed class Connection(
        TcpClient client,
        NetworkStream stream,
        PipeReader reader,
        IClock clock,
        LiveMarketDataRuntimeSettings settings,
        LiveGatewayConnectionInfo info) : ILiveGatewayConnection
    {
        public LiveGatewayConnectionInfo Info { get; } = info;

        public async IAsyncEnumerable<LiveGatewayEvent> ReadAllAsync(
            [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            await foreach (var value in DatabentoDbnDecoder.ReadRecordsAsync(reader,
                               settings.TsOutEnabled, settings.MaximumRecordBytes, clock,
                               cancellationToken))
                yield return value;
        }

        public async ValueTask DisposeAsync()
        {
            await reader.CompleteAsync();
            await stream.DisposeAsync();
            client.Dispose();
        }
    }
}
