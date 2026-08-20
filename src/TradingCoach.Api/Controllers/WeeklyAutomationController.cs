using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TradingCoach.Api.Mapping;
using TradingCoach.Application.Models;
using TradingCoach.Application.Services;
using TradingCoach.Contracts.Automation;
using TradingCoach.Contracts.Importing;

namespace TradingCoach.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/automation/weekly-review")]
public sealed class WeeklyAutomationController(
    IWeeklyAutomationService service,
    IAiOperationsTelemetryService telemetry) : ControllerBase
{
    [HttpGet("settings")]
    public async Task<ActionResult<WeeklyAutomationSettingsResponse>> GetSettings(CancellationToken token) =>
        Ok(ApiContractMapper.Map(await service.GetSettingsAsync(token)));

    [HttpPut("settings")]
    public async Task<ActionResult<WeeklyAutomationSettingsResponse>> UpdateSettings(
        UpdateWeeklyAutomationSettingsRequest request, CancellationToken token)
    {
        var result = await service.UpdateSettingsAsync(new(request.IsEnabled, request.TimeZoneId,
            request.RunDay, request.RunTimeLocal, request.GenerateStatistics, request.GenerateAiAnalysis,
            (TradingCoach.Domain.Enums.WeeklyReviewAiOutputLanguage)request.AiOutputLanguage,
            request.IncludeTradeNotes, request.IncludeJournalExcerpts, request.IncludeSetupDescriptions,
            request.IncludeMistakeNotes, request.SendInAppNotification, request.SendEmailNotification,
            request.MonthlyAiBudgetEnabled, request.MonthlyAiBudgetUsd,
            request.MaxAutomaticAiAnalysesPerDay, request.TradingAccountIds), token);
        return Ok(ApiContractMapper.Map(result));
    }

    [HttpGet("next-run")]
    public async Task<ActionResult<WeeklyScheduleOccurrenceResponse>> GetNextRun(CancellationToken token) =>
        Ok(ApiContractMapper.Map(await service.GetNextRunAsync(token)));

    [HttpGet("history")]
    public async Task<ActionResult<PagedResponse<WeeklyAutomationRunResponse>>> GetHistory(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken token = default)
    {
        var result = await service.GetHistoryAsync(page, pageSize, token);
        return Ok(new PagedResponse<WeeklyAutomationRunResponse>(result.Items.Select(ApiContractMapper.Map).ToArray(),
            result.Page, result.PageSize, result.TotalCount));
    }

    [HttpGet("history/{runId:guid}")]
    public async Task<ActionResult<WeeklyAutomationRunResponse>> GetRun(Guid runId, CancellationToken token)
    {
        var result = await service.GetRunAsync(runId, token);
        return result is null ? NotFound() : Ok(ApiContractMapper.Map(result));
    }

    [HttpPost("history/{runId:guid}/retry")]
    public async Task<ActionResult<WeeklyAutomationRunResponse>> Retry(Guid runId, CancellationToken token)
    {
        var result = await service.RetryAsync(runId, token);
        return result is null ? NotFound() : Accepted(ApiContractMapper.Map(result));
    }

    [HttpGet("ai-usage")]
    public async Task<ActionResult<AiUsageTelemetryResponse>> GetAiUsage(
        [FromQuery] DateOnly? from = null, [FromQuery] DateOnly? to = null,
        CancellationToken token = default)
    {
        var end = to ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var start = from ?? end.AddDays(-29);
        return Ok(ApiContractMapper.Map(await telemetry.GetAsync(new(start, end), token)));
    }
}
