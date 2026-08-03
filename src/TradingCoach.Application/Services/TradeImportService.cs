using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Exceptions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Entities;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Services;

internal sealed class TradeImportService(
    ITradingCoachDbContext dbContext,
    ICurrentUser currentUser,
    IClock clock,
    IEnumerable<IBrokerTradeFileParser> parsers,
    IExecutionGroupingService groupingService) : ITradeImportService
{
    private const int ErrorSampleLimit = 25;

    public async Task<TradeImportResult> ImportAsync(
        TradeImportCommand command,
        CancellationToken cancellationToken)
    {
        var userId = GetRequiredUserId();
        _ = await dbContext.FindTradingAccountAsync(command.TradingAccountId, userId, cancellationToken)
            ?? throw new EntityNotFoundException(nameof(TradingAccount), command.TradingAccountId);
        var parser = parsers.SingleOrDefault(parser => parser.Source == command.Source)
            ?? throw new TradingCoach.Domain.Exceptions.DomainValidationException(
                $"Import source '{command.Source}' is not supported.");
        var (buffer, fileHash) = await BufferAndHashAsync(command.Content, cancellationToken);
        await using var bufferedContent = buffer;
        var duplicateBatch = await dbContext.FindImportBatchByHashAsync(
            command.TradingAccountId,
            parser.Source,
            fileHash,
            cancellationToken);
        if (duplicateBatch is not null)
        {
            throw new DuplicateImportFileException(duplicateBatch.Id);
        }

        var safeFileName = SanitizeFileName(command.OriginalFileName);
        await using var transaction = await dbContext.BeginTransactionAsync(cancellationToken);
        var batch = ImportBatch.Start(
            command.TradingAccountId,
            parser.Source,
            safeFileName,
            fileHash,
            clock.UtcNow);
        dbContext.AddImportBatch(batch);
        await dbContext.SaveChangesAsync(cancellationToken);

        var parseResult = await parser.ParseAsync(
            bufferedContent,
            new(command.SourceTimeZoneId),
            cancellationToken);
        if (parseResult.IsFatal)
        {
            batch.Fail(parseResult.FatalError!, clock.UtcNow);
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return MapResult(batch, [], [new(0, "FATAL_PARSE_ERROR", parseResult.FatalError!)]);
        }

        foreach (var error in parseResult.Errors)
        {
            dbContext.AddImportRowError(new ImportRowError(
                batch.Id,
                error.SourceRowNumber,
                error.ErrorCode,
                error.ErrorMessage,
                error.RawDataJson,
                clock.UtcNow));
        }

        var candidates = parseResult.Rows
            .Select(row => new Candidate(row, CreateSourceExecutionKey(command.TradingAccountId, parser.Source, row)))
            .ToArray();
        var existingKeys = await dbContext.FindExistingSourceExecutionKeysAsync(
            command.TradingAccountId,
            candidates.Select(candidate => candidate.SourceExecutionKey).Distinct().ToArray(),
            cancellationToken);
        var seenInFile = new HashSet<string>(StringComparer.Ordinal);
        var importedExecutions = new List<ImportedExecution>(candidates.Length);

        foreach (var candidate in candidates)
        {
            var row = candidate.Row;
            var execution = new ImportedExecution(
                batch.Id,
                command.TradingAccountId,
                row.SourceRowNumber,
                row.Instrument,
                row.ContractSymbol,
                row.Side,
                row.Price,
                row.Quantity,
                row.ExecutedAt,
                row.Commission,
                row.Fees,
                row.ExternalExecutionId,
                row.ExternalOrderId,
                candidate.SourceExecutionKey,
                Sha256(row.RawDataJson),
                row.RawDataJson,
                clock.UtcNow);
            if (existingKeys.Contains(candidate.SourceExecutionKey)
                || !seenInFile.Add(candidate.SourceExecutionKey))
            {
                execution.MarkDuplicate(clock.UtcNow);
            }

            importedExecutions.Add(execution);
            dbContext.AddImportedExecution(execution);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        var groupingResult = await groupingService.GroupAsync(batch.Id, cancellationToken);
        var importedRows = importedExecutions.Count(execution =>
            execution.Status == ImportedExecutionStatus.Grouped);
        var duplicateRows = importedExecutions.Count(execution =>
            execution.Status == ImportedExecutionStatus.Duplicate);
        var skippedRows = duplicateRows + groupingResult.SkippedRows;
        var errors = parseResult.Errors
            .Select(error => new ImportErrorModel(
                error.SourceRowNumber,
                error.ErrorCode,
                error.ErrorMessage))
            .Concat(groupingResult.Errors)
            .OrderBy(error => error.SourceRowNumber)
            .ToArray();
        batch.Complete(
            parseResult.TotalRows,
            importedRows,
            skippedRows,
            parseResult.Errors.Count,
            groupingResult.CreatedTrades,
            groupingResult.CreatedExecutions,
            errors.Length == 0 ? null : $"{errors.Length} row(s) require attention.",
            clock.UtcNow);
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return MapResult(batch, groupingResult.Warnings, errors);
    }

    public async Task<IReadOnlyList<ImportBatchModel>> ListAsync(
        Guid tradingAccountId,
        CancellationToken cancellationToken)
    {
        var userId = GetRequiredUserId();
        _ = await dbContext.FindTradingAccountAsync(tradingAccountId, userId, cancellationToken)
            ?? throw new EntityNotFoundException(nameof(TradingAccount), tradingAccountId);
        var batches = await dbContext.ListImportBatchesAsync(tradingAccountId, userId, cancellationToken);
        return batches.Select(Map).ToArray();
    }

    public async Task<ImportBatchModel?> GetAsync(
        Guid tradingAccountId,
        Guid importBatchId,
        CancellationToken cancellationToken)
    {
        var batch = await dbContext.FindImportBatchAsync(
            importBatchId,
            tradingAccountId,
            GetRequiredUserId(),
            includeRows: false,
            cancellationToken);
        return batch is null ? null : Map(batch);
    }

    public async Task<PagedResult<ImportRowModel>?> ListRowsAsync(
        Guid tradingAccountId,
        Guid importBatchId,
        int page,
        int pageSize,
        ImportedExecutionStatus? status,
        CancellationToken cancellationToken)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var batch = await dbContext.FindImportBatchAsync(
            importBatchId,
            tradingAccountId,
            GetRequiredUserId(),
            includeRows: true,
            cancellationToken);
        if (batch is null)
        {
            return null;
        }

        var rows = batch.ImportedExecutions.Select(execution => new ImportRowModel(
                execution.Id,
                execution.SourceRowNumber,
                execution.Instrument,
                execution.ContractSymbol,
                execution.Side,
                execution.Price,
                execution.Quantity,
                execution.ExecutedAt,
                execution.Status,
                execution.TradeId,
                execution.ErrorCode,
                execution.ErrorMessage))
            .Concat(batch.RowErrors.Select(error => new ImportRowModel(
                error.Id,
                error.SourceRowNumber,
                null,
                null,
                null,
                null,
                null,
                null,
                ImportedExecutionStatus.Failed,
                null,
                error.ErrorCode,
                error.ErrorMessage)))
            .Where(row => status is null || row.Status == status)
            .OrderBy(row => row.SourceRowNumber)
            .ThenBy(row => row.Id)
            .ToArray();
        return new(
            rows.Skip((page - 1) * pageSize).Take(pageSize).ToArray(),
            page,
            pageSize,
            rows.Length);
    }

    private Guid GetRequiredUserId() => currentUser.IsAuthenticated
        ? currentUser.UserId
        : throw new UnauthenticatedUserException();

    private static async Task<(MemoryStream Stream, string Hash)> BufferAndHashAsync(
        Stream content,
        CancellationToken cancellationToken)
    {
        var buffer = new MemoryStream();
        using var incrementalHash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var chunk = new byte[81_920];
        int bytesRead;
        while ((bytesRead = await content.ReadAsync(chunk, cancellationToken)) > 0)
        {
            incrementalHash.AppendData(chunk, 0, bytesRead);
            await buffer.WriteAsync(chunk.AsMemory(0, bytesRead), cancellationToken);
        }

        buffer.Position = 0;
        return (buffer, Convert.ToHexString(incrementalHash.GetHashAndReset()).ToLowerInvariant());
    }

    private static string CreateSourceExecutionKey(
        Guid tradingAccountId,
        ImportSource source,
        NormalizedBrokerExecutionRow row)
    {
        var canonical = row.ExternalExecutionId is not null
            ? string.Join('|', tradingAccountId.ToString("D"), source, row.ExternalExecutionId.Trim())
            : string.Join(
                '|',
                tradingAccountId.ToString("D"),
                source,
                row.ContractSymbol ?? row.Instrument,
                row.Side,
                DecimalCanonical(row.Quantity),
                DecimalCanonical(row.Price),
                row.ExecutedAt.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture),
                DecimalCanonical(row.Commission),
                DecimalCanonical(row.Fees),
                row.ExternalOrderId?.Trim() ?? string.Empty);
        return Sha256(canonical);
    }

    private static string DecimalCanonical(decimal value) =>
        value.ToString("0.############################", CultureInfo.InvariantCulture);

    private static string Sha256(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();

    private static string SanitizeFileName(string fileName)
    {
        var safe = Path.GetFileName(fileName.Trim());
        if (string.IsNullOrWhiteSpace(safe))
        {
            return "tradovate.csv";
        }

        return safe.Length <= 260 ? safe : safe[..260];
    }

    private static TradeImportResult MapResult(
        ImportBatch batch,
        IReadOnlyList<string> warnings,
        IReadOnlyList<ImportErrorModel> errors) =>
        new(
            batch.Id,
            batch.Status,
            batch.OriginalFileName,
            batch.FileHash!,
            batch.TotalRows,
            batch.ImportedRows,
            batch.SkippedRows,
            batch.FailedRows,
            batch.CreatedTrades,
            batch.CreatedExecutions,
            warnings,
            errors.Take(ErrorSampleLimit).ToArray());

    private static ImportBatchModel Map(ImportBatch batch) =>
        new(
            batch.Id,
            batch.TradingAccountId,
            batch.Source,
            batch.OriginalFileName,
            batch.FileHash,
            batch.Status,
            batch.TotalRows,
            batch.ImportedRows,
            batch.SkippedRows,
            batch.FailedRows,
            batch.CreatedTrades,
            batch.CreatedExecutions,
            batch.ErrorSummary,
            batch.StartedAt,
            batch.CompletedAt,
            batch.CreatedAt);

    private sealed record Candidate(
        NormalizedBrokerExecutionRow Row,
        string SourceExecutionKey);
}
