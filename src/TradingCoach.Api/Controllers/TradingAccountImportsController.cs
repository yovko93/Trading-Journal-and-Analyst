using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TradingCoach.Api.Mapping;
using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Models;
using TradingCoach.Contracts.Importing;
using DomainImportSource = TradingCoach.Domain.Enums.ImportSource;
using ContractStatus = TradingCoach.Contracts.Enums.ImportedExecutionStatus;
using DomainStatus = TradingCoach.Domain.Enums.ImportedExecutionStatus;

namespace TradingCoach.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/trading-accounts/{tradingAccountId:guid}/imports")]
public sealed class TradingAccountImportsController(
    ITradeImportService importService,
    IConfiguration configuration) : ControllerBase
{
    [HttpPost("tradovate")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType<TradeImportResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [RequestFormLimits(MultipartBodyLengthLimit = 20 * 1024 * 1024)]
    [RequestSizeLimit(20 * 1024 * 1024)]
    public Task<ActionResult<TradeImportResponse>> UploadTradovate(
        Guid tradingAccountId,
        IFormFile file,
        [FromForm] string? sourceTimeZoneId,
        CancellationToken cancellationToken) =>
        UploadCsv(
            tradingAccountId,
            file,
            sourceTimeZoneId,
            DomainImportSource.TradovateCsv,
            "Tradovate",
            cancellationToken);

    [HttpPost("topstep")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType<TradeImportResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [RequestFormLimits(MultipartBodyLengthLimit = 20 * 1024 * 1024)]
    [RequestSizeLimit(20 * 1024 * 1024)]
    public Task<ActionResult<TradeImportResponse>> UploadTopstep(
        Guid tradingAccountId,
        IFormFile file,
        [FromForm] string? sourceTimeZoneId,
        CancellationToken cancellationToken) =>
        UploadCsv(
            tradingAccountId,
            file,
            sourceTimeZoneId,
            DomainImportSource.TopstepCsv,
            "Topstep",
            cancellationToken);

    private async Task<ActionResult<TradeImportResponse>> UploadCsv(
        Guid tradingAccountId,
        IFormFile file,
        string? sourceTimeZoneId,
        DomainImportSource source,
        string sourceDisplayName,
        CancellationToken cancellationToken)
    {
        var maximumSize = configuration.GetValue<long?>("Imports:MaximumFileSizeBytes")
            ?? 20 * 1024 * 1024;
        if (file.Length <= 0)
        {
            return BadRequest(new ProblemDetails
            {
                Status = 400,
                Title = "Empty import file",
                Detail = $"Select a non-empty {sourceDisplayName} CSV file.",
            });
        }

        if (file.Length > maximumSize)
        {
            return Problem(
                title: "Import file is too large",
                detail: $"The maximum allowed file size is {maximumSize} bytes.",
                statusCode: StatusCodes.Status413PayloadTooLarge);
        }

        if (!string.Equals(Path.GetExtension(file.FileName), ".csv", StringComparison.OrdinalIgnoreCase))
        {
            return BadRequest(new ProblemDetails
            {
                Status = 400,
                Title = "Unsupported import file",
                Detail = $"{sourceDisplayName} imports must use a .csv file extension.",
            });
        }

        await using var stream = file.OpenReadStream();
        if (!stream.CanRead)
        {
            return BadRequest(new ProblemDetails
            {
                Status = 400,
                Title = "Unreadable import file",
                Detail = "The uploaded CSV stream cannot be read.",
            });
        }

        var result = await importService.ImportAsync(
            new TradeImportCommand(tradingAccountId, source, file.FileName, stream, sourceTimeZoneId),
            cancellationToken);
        return Ok(ApiContractMapper.Map(result));
    }

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<ImportBatchResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ImportBatchResponse>>> List(
        Guid tradingAccountId,
        CancellationToken cancellationToken)
    {
        var batches = await importService.ListAsync(tradingAccountId, cancellationToken);
        return Ok(batches.Select(ApiContractMapper.Map).ToArray());
    }

    [HttpGet("{importBatchId:guid}")]
    [ProducesResponseType<ImportBatchResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ImportBatchResponse>> Get(
        Guid tradingAccountId,
        Guid importBatchId,
        CancellationToken cancellationToken)
    {
        var batch = await importService.GetAsync(tradingAccountId, importBatchId, cancellationToken);
        return batch is null
            ? NotFound(new ProblemDetails { Status = 404, Title = "Import batch not found" })
            : Ok(ApiContractMapper.Map(batch));
    }

    [HttpGet("{importBatchId:guid}/rows")]
    [ProducesResponseType<PagedResponse<ImportRowResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PagedResponse<ImportRowResponse>>> ListRows(
        Guid tradingAccountId,
        Guid importBatchId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        [FromQuery] ContractStatus? status = null,
        CancellationToken cancellationToken = default)
    {
        var rows = await importService.ListRowsAsync(
            tradingAccountId,
            importBatchId,
            page,
            pageSize,
            status is null ? null : (DomainStatus)status,
            cancellationToken);
        return rows is null
            ? NotFound(new ProblemDetails { Status = 404, Title = "Import batch not found" })
            : Ok(ApiContractMapper.Map(rows));
    }
}
