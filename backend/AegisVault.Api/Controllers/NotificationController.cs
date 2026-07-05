using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using AegisVault.Api.Domain.Controls;
using AegisVault.Api.Domain.Entities.App;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AegisVault.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/notifications")]
public class NotificationController : ControllerBase
{
    private readonly NotificationControl control;

    public NotificationController(NotificationControl control)
    {
        this.control = control;
    }

    [HttpGet]
    public async Task<ActionResult<NotificationListResponse>> GetNotifications(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();

        try
        {
            var items = await control.GetCurrentUserNotificationsAsync(userId.Value, page, pageSize, cancellationToken);
            var total = await control.GetTotalCountAsync(userId.Value, cancellationToken);
            return Ok(new NotificationListResponse(items.Select(ToResponse).ToList(), total, page, pageSize));
        }
        catch (ArgumentOutOfRangeException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpGet("unread-count")]
    public async Task<ActionResult<UnreadNotificationCountResponse>> GetUnreadCount(CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();
        return Ok(new UnreadNotificationCountResponse(await control.GetUnreadCountAsync(userId.Value, cancellationToken)));
    }

    [HttpPatch("{notificationId:guid}/read")]
    public async Task<IActionResult> MarkRead(Guid notificationId, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();

        var updated = await control.MarkNotificationAsReadAsync(userId.Value, notificationId, cancellationToken);
        return updated ? NoContent() : NotFound(new { error = "Notification not found." });
    }

    private static NotificationResponse ToResponse(Notification notification)
    {
        return new NotificationResponse(
            notification.NotificationId,
            notification.RelatedTransactionId,
            notification.RelatedWalletProfileId,
            notification.EventType.ToString(),
            notification.Channel.ToString(),
            notification.Title ?? "Security notification",
            notification.MaskedMessage ?? "A security event was recorded.",
            notification.DeliveryStatus.ToString(),
            notification.RetryCount,
            notification.CreatedAt,
            notification.SentAt,
            notification.FailedAt,
            notification.ReadAt);
    }

    private Guid? GetUserId()
    {
        var claim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        return Guid.TryParse(claim, out var userId) ? userId : null;
    }
}

public sealed record NotificationListResponse(
    IReadOnlyList<NotificationResponse> Items,
    int Total,
    int Page,
    int PageSize);

public sealed record NotificationResponse(
    Guid NotificationId,
    Guid? RelatedTransactionId,
    Guid? RelatedWalletProfileId,
    string EventType,
    string Channel,
    string Title,
    string MaskedMessage,
    string DeliveryStatus,
    int RetryCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset? SentAt,
    DateTimeOffset? FailedAt,
    DateTimeOffset? ReadAt);

public sealed record UnreadNotificationCountResponse(int Count);
