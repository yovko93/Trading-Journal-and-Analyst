using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using TradingCoach.Contracts.Enums;
using TradingCoach.Contracts.Importing;
using TradingCoach.Contracts.Trades;

namespace TradingCoach.IntegrationTests;

[Collection(PostgreSqlTestGroup.Name)]
public sealed class ImportWorkflowTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task SameBinaryFileWithDifferentNameReturnsConflictAndExistingBatchId()
    {
        using var client = await CreateAuthenticatedClientAsync();
        var account = await AuthenticationAndOwnershipTests.CreateAccountAsync(client, "File duplicate");
        var csv = AuthenticationAndOwnershipTests.StandardCsv($"file-{Guid.NewGuid():N}");
        using var firstContent = AuthenticationAndOwnershipTests.CsvContent(csv, "first.csv");
        var first = await client.PostAsync(
            $"/api/trading-accounts/{account.Id:D}/imports/tradovate",
            firstContent);
        var firstResult = await first.Content.ReadFromJsonAsync<TradeImportResponse>();
        using var renamedContent = AuthenticationAndOwnershipTests.CsvContent(csv, "renamed.csv");

        var duplicate = await client.PostAsync(
            $"/api/trading-accounts/{account.Id:D}/imports/tradovate",
            renamedContent);
        var problem = await duplicate.Content.ReadFromJsonAsync<Dictionary<string, object>>();

        duplicate.StatusCode.Should().Be(HttpStatusCode.Conflict);
        problem.Should().ContainKey("existingImportBatchId");
        problem!["existingImportBatchId"].ToString().Should()
            .ContainEquivalentOf(firstResult!.ImportBatchId.ToString());
    }

    [Fact]
    public async Task DifferentFileWithExistingExternalExecutionIdMarksDuplicate()
    {
        using var client = await CreateAuthenticatedClientAsync();
        var account = await AuthenticationAndOwnershipTests.CreateAccountAsync(client, "Execution duplicate");
        var executionId = $"exec-{Guid.NewGuid():N}";
        await UploadAsync(client, account.Id, AuthenticationAndOwnershipTests.StandardCsv(executionId), "initial.csv");
        var changedBytes = $"Instrument,Action,Quantity,Execution Price,Execution Time,Exec Id,Commission,Fees\nNQ,Buy,1,20001,2026-07-31T13:31:00Z,{executionId},1,0.25";

        var duplicate = await UploadAsync(client, account.Id, changedBytes, "changed.csv");
        var rows = await client.GetFromJsonAsync<PagedResponse<ImportRowResponse>>(
            $"/api/trading-accounts/{account.Id:D}/imports/{duplicate.ImportBatchId:D}/rows");

        duplicate.SkippedRows.Should().Be(1);
        duplicate.CreatedExecutions.Should().Be(0);
        rows!.Items.Should().ContainSingle().Which.Status.Should().Be(ImportedExecutionStatus.Duplicate);
    }

    [Fact]
    public async Task IdenticalFingerprintWithoutExternalIdIsDuplicateAcrossRequests()
    {
        using var client = await CreateAuthenticatedClientAsync();
        var account = await AuthenticationAndOwnershipTests.CreateAccountAsync(client, "Fingerprint duplicate");
        const string firstCsv = "Symbol,Side,Qty,Price,Timestamp,Order ID,Commission,Fees\nMES,Buy,2,6400.25,2026-07-31T13:30:00Z,order-1,1,0.5";
        const string secondCsv = "Product,Action,Size,Fill Price,Fill Time,Order Number,Broker Commission,Exchange Fees\nMES,B,2.0000,6400.250000,2026-07-31T13:30:00+00:00,order-1,1.00,0.50";
        await UploadAsync(client, account.Id, firstCsv, "first.csv");

        var second = await UploadAsync(client, account.Id, secondCsv, "second.csv");

        second.SkippedRows.Should().Be(1);
        second.CreatedExecutions.Should().Be(0);
    }

    [Fact]
    public async Task ValidAndFailedRowsProduceCorrectBatchCounters()
    {
        using var client = await CreateAuthenticatedClientAsync();
        var account = await AuthenticationAndOwnershipTests.CreateAccountAsync(client, "Row errors");
        var csv = $"Symbol,Side,Qty,Price,Timestamp,Execution ID,Commission,Fees\nNQ,Buy,1,20000,2026-07-31T13:30:00Z,ok-{Guid.NewGuid():N},1,0.25\nNQ,Hold,0,0,not-a-time,bad-{Guid.NewGuid():N},-1,-1";

        var result = await UploadAsync(client, account.Id, csv, "mixed.csv");
        var rows = await client.GetFromJsonAsync<PagedResponse<ImportRowResponse>>(
            $"/api/trading-accounts/{account.Id:D}/imports/{result.ImportBatchId:D}/rows");

        result.Status.Should().Be(ImportStatus.CompletedWithErrors);
        result.TotalRows.Should().Be(2);
        result.ImportedRows.Should().Be(1);
        result.FailedRows.Should().Be(1);
        result.CreatedExecutions.Should().Be(1);
        rows!.Items.Should().HaveCount(2);
        rows.Items.Should().Contain(row => row.Status == ImportedExecutionStatus.Failed);
    }

    [Fact]
    public async Task CompleteImportPersistsGroupedTradeAndCalculations()
    {
        using var client = await CreateAuthenticatedClientAsync();
        var account = await AuthenticationAndOwnershipTests.CreateAccountAsync(client, "Complete transaction");
        var prefix = Guid.NewGuid().ToString("N");
        var csv = $"Symbol,Contract,Side,Qty,Price,Timestamp,Execution ID,Commission,Fees\nNQ,NQU6,Buy,2,20000,2026-07-31T13:30:00Z,{prefix}-open,1,0.25\nNQ,NQU6,Sell,2,20005,2026-07-31T13:31:00Z,{prefix}-close,1,0.25";

        var result = await UploadAsync(client, account.Id, csv, "complete.csv");
        var trades = await client.GetFromJsonAsync<PagedResponse<TradeResponse>>(
            $"/api/trades?tradingAccountId={account.Id:D}");

        result.Status.Should().Be(ImportStatus.Completed);
        result.CreatedTrades.Should().Be(1);
        result.CreatedExecutions.Should().Be(2);
        trades!.Items.Should().ContainSingle();
        trades.Items[0].Status.Should().Be(TradeStatus.Closed);
        trades.Items[0].GrossProfitLoss.Should().Be(200m);
        trades.Items[0].NetProfitLoss.Should().Be(197.5m);
    }

    [Fact]
    public async Task PerformanceExportReconstructsRepeatedFillsAndCreatesClosedTrades()
    {
        using var client = await CreateAuthenticatedClientAsync();
        var account = await AuthenticationAndOwnershipTests.CreateAccountAsync(client, "Performance export");
        var prefix = Guid.NewGuid().ToString("N");
        var csv = "symbol,_priceFormat,_priceFormatType,_tickSize,buyFillId,sellFillId,qty,buyPrice,sellPrice,pnl,boughtTimestamp,soldTimestamp,duration\n"
            + $"MNQU6,-2,0,0.25,{prefix}-buy-1,{prefix}-sell-1,2,100,105,$20.00,07/28/2026 10:00:00,07/28/2026 10:01:00,60sec\n"
            + $"MNQU6,-2,0,0.25,{prefix}-buy-1,{prefix}-sell-2,1,100,106,$12.00,07/28/2026 10:00:00,07/28/2026 10:02:00,120sec\n"
            + $"NQU6,-2,0,0.25,{prefix}-buy-2,{prefix}-sell-3,1,200,205,$(100.00),07/28/2026 13:01:00,07/28/2026 13:00:00,60sec";

        var result = await UploadAsync(client, account.Id, csv, "performance.csv");
        var trades = await client.GetFromJsonAsync<PagedResponse<TradeResponse>>(
            $"/api/trades?tradingAccountId={account.Id:D}&pageSize=10");

        result.Status.Should().Be(ImportStatus.Completed);
        result.TotalRows.Should().Be(3);
        result.ImportedRows.Should().Be(5);
        result.CreatedExecutions.Should().Be(5);
        result.CreatedTrades.Should().Be(2);
        trades!.Items.Should().HaveCount(2);
        trades.Items.Should().OnlyContain(trade => trade.Status == TradeStatus.Closed);
        trades.Items.Should().Contain(trade => trade.Instrument == "MNQ"
            && trade.Direction == TradeDirection.Long
            && trade.NetProfitLoss == 32m);
        trades.Items.Should().Contain(trade => trade.Instrument == "NQ"
            && trade.Direction == TradeDirection.Short
            && trade.NetProfitLoss == 100m);
    }

    [Fact]
    public async Task TopstepExportCreatesClosedTradesWithGrossPnlAndCosts()
    {
        using var client = await CreateAuthenticatedClientAsync();
        var account = await AuthenticationAndOwnershipTests.CreateAccountAsync(client, "Topstep export");
        var prefix = Guid.NewGuid().ToString("N");
        var csv = "Id,ContractName,EnteredAt,ExitedAt,EntryPrice,ExitPrice,Fees,PnL,Size,Type,TradeDay,TradeDuration,Commissions\n"
            + $"{prefix}-1,MNQU6,07/10/2026 10:00:00 +03:00,07/10/2026 10:01:00 +03:00,100,105,0.72,20,2,Long,07/10/2026 00:00:00 -05:00,00:01:00,0.50\n"
            + $"{prefix}-2,NQU6,07/10/2026 11:00:00 +03:00,07/10/2026 11:01:00 +03:00,200,198,1.20,40,1,Short,07/10/2026 00:00:00 -05:00,00:01:00,0.50";
        using var content = AuthenticationAndOwnershipTests.CsvContent(csv, "topstep.csv");

        var response = await client.PostAsync(
            $"/api/trading-accounts/{account.Id:D}/imports/topstep",
            content);
        var result = await response.Content.ReadFromJsonAsync<TradeImportResponse>();
        var trades = await client.GetFromJsonAsync<PagedResponse<TradeResponse>>(
            $"/api/trades?tradingAccountId={account.Id:D}&pageSize=10");
        var history = await client.GetFromJsonAsync<IReadOnlyList<ImportBatchResponse>>(
            $"/api/trading-accounts/{account.Id:D}/imports");

        response.EnsureSuccessStatusCode();
        result!.Status.Should().Be(ImportStatus.Completed);
        result.TotalRows.Should().Be(2);
        result.ImportedRows.Should().Be(4);
        result.CreatedExecutions.Should().Be(4);
        result.CreatedTrades.Should().Be(2);
        trades!.Items.Should().Contain(trade => trade.Instrument == "MNQ"
            && trade.Direction == TradeDirection.Long
            && trade.GrossProfitLoss == 20m
            && trade.NetProfitLoss == 18.78m);
        trades.Items.Should().Contain(trade => trade.Instrument == "NQ"
            && trade.Direction == TradeDirection.Short
            && trade.GrossProfitLoss == 40m
            && trade.NetProfitLoss == 38.3m);
        history.Should().ContainSingle().Which.Source.Should().Be(ImportSource.TopstepCsv);
    }

    [Fact]
    public async Task ReversalPersistsTwoTradeExecutionFragments()
    {
        using var client = await CreateAuthenticatedClientAsync();
        var account = await AuthenticationAndOwnershipTests.CreateAccountAsync(client, "Reversal");
        var prefix = Guid.NewGuid().ToString("N");
        var csv = $"Symbol,Contract,Side,Qty,Price,Timestamp,Execution ID,Commission,Fees\nNQ,NQU6,Buy,2,20000,2026-07-31T13:30:00Z,{prefix}-open,1,0.2\nNQ,NQU6,Sell,5,19999,2026-07-31T13:31:00Z,{prefix}-reverse,5,1";

        var result = await UploadAsync(client, account.Id, csv, "reversal.csv");
        var trades = await client.GetFromJsonAsync<PagedResponse<TradeResponse>>(
            $"/api/trades?tradingAccountId={account.Id:D}&pageSize=10");

        result.CreatedTrades.Should().Be(2);
        result.CreatedExecutions.Should().Be(3);
        trades!.Items.Should().HaveCount(2);
        trades.Items.Should().Contain(trade => trade.Direction == TradeDirection.Long
            && trade.Status == TradeStatus.Closed
            && trade.ExecutionCount == 2);
        trades.Items.Should().Contain(trade => trade.Direction == TradeDirection.Short
            && trade.Status == TradeStatus.Open
            && trade.OpenQuantity == 3m);
    }

    private async Task<HttpClient> CreateAuthenticatedClientAsync()
    {
        var client = fixture.CreateApiClient();
        await AuthenticationAndOwnershipTests.AuthenticateAsync(
            client,
            AuthenticationAndOwnershipTests.UniqueEmail());
        return client;
    }

    private static async Task<TradeImportResponse> UploadAsync(
        HttpClient client,
        Guid accountId,
        string csv,
        string fileName)
    {
        using var content = AuthenticationAndOwnershipTests.CsvContent(csv, fileName);
        var response = await client.PostAsync(
            $"/api/trading-accounts/{accountId:D}/imports/tradovate",
            content);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TradeImportResponse>())!;
    }
}
