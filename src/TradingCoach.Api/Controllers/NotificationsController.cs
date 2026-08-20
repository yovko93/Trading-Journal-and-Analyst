using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TradingCoach.Api.Mapping;
using TradingCoach.Application.Models;
using TradingCoach.Application.Services;
using TradingCoach.Contracts.Importing;
using TradingCoach.Contracts.Notifications;
using ContractNotificationType = TradingCoach.Contracts.Enums.NotificationType;
using DomainNotificationType = TradingCoach.Domain.Enums.NotificationType;

namespace TradingCoach.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/notifications")]
public sealed class NotificationsController(INotificationService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResponse<NotificationResponse>>> List(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 25, [FromQuery] bool? isRead = null,
        [FromQuery] ContractNotificationType? type = null, [FromQuery] DateTimeOffset? from = null,
        [FromQuery] DateTimeOffset? to = null, CancellationToken token = default)
    {
        var result = await service.ListAsync(new NotificationQuery(page, pageSize, isRead,
            type is null ? null : (DomainNotificationType)type, from, to), token);
        return Ok(new PagedResponse<NotificationResponse>(result.Items.Select(ApiContractMapper.Map).ToArray(),
            result.Page, result.PageSize, result.TotalCount));
    }

    [HttpGet("unread-count")]
    public async Task<ActionResult<UnreadNotificationCountResponse>> UnreadCount(CancellationToken token) =>
        Ok(new UnreadNotificationCountResponse(await service.GetUnreadCountAsync(token)));

    [HttpPost("{id:guid}/read")]
    public async Task<ActionResult<NotificationResponse>> MarkRead(Guid id, CancellationToken token)
    {
        var value = await service.MarkReadAsync(id, token);
        return value is null ? NotFound() : Ok(ApiContractMapper.Map(value));
    }

    [HttpPost("read-all")]
    public async Task<ActionResult<MarkAllNotificationsReadResponse>> MarkAllRead(CancellationToken token) =>
        Ok(new MarkAllNotificationsReadResponse(await service.MarkAllReadAsync(token)));
}
