using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProcureMind.Application.Common;
using ProcureMind.Application.Notifications;

namespace ProcureMind.API.Controllers;

[ApiController]
[Route("api/v1/notifications")]
[Authorize]
public class NotificationsController : ControllerBase
{
    private readonly INotificationService _notificationService;

    public NotificationsController(INotificationService notificationService)
    {
        _notificationService = notificationService;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<NotificationDto>>> GetMine(
        [FromQuery] NotificationListQuery query,
        CancellationToken cancellationToken)
    {
        return Ok(await _notificationService.GetMineAsync(query, cancellationToken));
    }

    [HttpGet("unread-count")]
    public async Task<ActionResult<UnreadCountDto>> GetUnreadCount(CancellationToken cancellationToken)
    {
        return Ok(new UnreadCountDto(await _notificationService.GetUnreadCountAsync(cancellationToken)));
    }

    [HttpGet("outbox")]
    public async Task<ActionResult<PagedResult<EmailMessageDto>>> GetOutbox(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        return Ok(await _notificationService.GetOutboxAsync(page, pageSize, cancellationToken));
    }

    [HttpGet("email-mode")]
    public ActionResult<EmailModeDto> GetEmailMode()
    {
        return Ok(_notificationService.GetEmailMode());
    }

    [HttpPost("{id:guid}/read")]
    public async Task<IActionResult> MarkRead(Guid id, CancellationToken cancellationToken)
    {
        await _notificationService.MarkReadAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpPost("read-all")]
    public async Task<IActionResult> MarkAllRead(CancellationToken cancellationToken)
    {
        await _notificationService.MarkAllReadAsync(cancellationToken);
        return NoContent();
    }
}
