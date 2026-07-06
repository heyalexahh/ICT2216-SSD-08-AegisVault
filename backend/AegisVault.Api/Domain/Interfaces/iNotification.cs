using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Domain.Interfaces;

public interface iNotification
{
    Task<Guid> CreateNotificationAsync(CreateNotificationRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<Notification>> GetCurrentUserNotificationsAsync(Guid currentUserId, int page, int pageSize, CancellationToken cancellationToken);
    Task<int> GetUnreadCountAsync(Guid currentUserId, CancellationToken cancellationToken);
    Task<bool> MarkNotificationAsReadAsync(Guid currentUserId, Guid notificationId, CancellationToken cancellationToken);
}

public sealed record CreateNotificationRequest(
    Guid UserId,
    NotificationEventType EventType,
    NotificationChannel Channel,
    string TemplateCode,
    Guid? RelatedTransactionId = null,
    Guid? RelatedWalletProfileId = null);
