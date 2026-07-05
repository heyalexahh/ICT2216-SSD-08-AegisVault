using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Data.Interfaces.App;

public interface INotificationMapper
{
    Task InsertAsync(Notification notification, CancellationToken cancellationToken);
    Task<Notification?> FindAsync(Guid notificationId, CancellationToken cancellationToken);
    Task<IReadOnlyList<Notification>> GetForUserAsync(Guid userId, int page, int pageSize, CancellationToken cancellationToken);
    Task<IReadOnlyList<Notification>> GetForTransactionAsync(Guid transactionId, CancellationToken cancellationToken);
    Task<int> CountForUserAsync(Guid userId, CancellationToken cancellationToken);
    Task<int> CountUnreadAsync(Guid userId, CancellationToken cancellationToken);
    Task<bool> MarkReadAsync(Guid notificationId, Guid userId, DateTimeOffset readAt, CancellationToken cancellationToken);
    Task<string?> GetUserEmailAsync(Guid userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<Notification>> GetRetryCandidatesAsync(int maxRetryCount, DateTimeOffset notAfter, int limit, CancellationToken cancellationToken);
    Task UpdateDeliveryAsync(Guid notificationId, DeliveryStatus status, int retryCount, DateTimeOffset? sentAt, DateTimeOffset? failedAt, CancellationToken cancellationToken);
    Task<bool> ExistsRecentDuplicateAsync(Guid userId, NotificationEventType eventType, NotificationChannel channel, Guid? relatedTransactionId, Guid? relatedWalletProfileId, DateTimeOffset since, CancellationToken cancellationToken);
}
