using System.Security.Claims;
using AegisVault.Api.Domain.Entities.App;
using AegisVault.Api.Domain.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AegisVault.Api.Controllers;

// FR-5.2: serves the in-app notifications
[ApiController]
[Route("api/notifications")]
[Authorize]
public class NotificationController : ControllerBase
{
    private readonly iNotification notificationControl;

    public NotificationController(iNotification notificationControl)
    {
        this.notificationControl = notificationControl;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<NotificationResponse>>> GetNotifications(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();

        var notifications = await notificationControl.GetCurrentUserNotificationsAsync(userId.Value, page, pageSize, cancellationToken);
        return Ok(notifications.Select(ToResponse).ToList());
    }

    [HttpGet("unread-count")]
    public async Task<ActionResult> GetUnreadCount(CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();

        var count = await notificationControl.GetUnreadCountAsync(userId.Value, cancellationToken);
        return Ok(new { unreadCount = count });
    }

    [HttpPost("{notificationId:guid}/read")]
    public async Task<ActionResult> MarkAsRead(Guid notificationId, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();

        var updated = await notificationControl.MarkNotificationAsReadAsync(userId.Value, notificationId, cancellationToken);
        if (!updated) return NotFound(new { error = "Notification not found." });
        return Ok(new { message = "Notification marked as read." });
    }

    private Guid? GetUserId()
    {
        var value = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return Guid.TryParse(value, out var id) ? id : null;
    }

    private static NotificationResponse ToResponse(Notification notification) =>
        new(
            notification.NotificationId,
            notification.EventType,
            notification.Channel,
            notification.Title,
            notification.MaskedMessage,
            notification.DeliveryStatus,
            notification.CreatedAt,
            notification.ReadAt,
            notification.RelatedTransactionId,
            notification.RelatedWalletProfileId);
}

public sealed record NotificationResponse(
    Guid NotificationId,
    NotificationEventType EventType,
    NotificationChannel Channel,
    string? Title,
    string? Message,
    DeliveryStatus DeliveryStatus,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ReadAt,
    Guid? RelatedTransactionId,
    Guid? RelatedWalletProfileId);
