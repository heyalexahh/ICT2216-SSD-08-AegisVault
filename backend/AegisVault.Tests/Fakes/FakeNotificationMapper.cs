using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Tests.Fakes;

public class FakeNotificationMapper : INotificationMapper
{
    private readonly Dictionary<Guid, string> emails = new();
    private readonly List<Notification> notifications = [];

    public IReadOnlyList<Notification> Notifications => notifications;

    public void Seed(Notification notification) => notifications.Add(notification);

    public void SeedEmail(Guid userId, string email) => emails[userId] = email;

    public Task InsertAsync(Notification notification, CancellationToken cancellationToken)
    {
        notifications.Add(notification);
        return Task.CompletedTask;
    }

    public Task<Notification?> FindAsync(Guid notificationId, CancellationToken cancellationToken)
    {
        return Task.FromResult(notifications.FirstOrDefault(notification => notification.NotificationId == notificationId));
    }

    public Task<IReadOnlyList<Notification>> GetForUserAsync(Guid userId, int page, int pageSize, CancellationToken cancellationToken)
    {
        IReadOnlyList<Notification> rows = notifications
            .Where(notification => notification.UserId == userId)
            .OrderByDescending(notification => notification.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        return Task.FromResult(rows);
    }

    public Task<IReadOnlyList<Notification>> GetForTransactionAsync(Guid transactionId, CancellationToken cancellationToken)
    {
        IReadOnlyList<Notification> rows = notifications
            .Where(notification => notification.RelatedTransactionId == transactionId)
            .ToList();

        return Task.FromResult(rows);
    }

    public Task<int> CountForUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        return Task.FromResult(notifications.Count(notification => notification.UserId == userId));
    }

    public Task<int> CountUnreadAsync(Guid userId, CancellationToken cancellationToken)
    {
        return Task.FromResult(notifications.Count(notification => notification.UserId == userId && notification.ReadAt is null));
    }

    public Task<bool> MarkReadAsync(Guid notificationId, Guid userId, DateTimeOffset readAt, CancellationToken cancellationToken)
    {
        var notification = notifications.FirstOrDefault(row => row.NotificationId == notificationId && row.UserId == userId);
        if (notification is null)
        {
            return Task.FromResult(false);
        }

        notification.ReadAt = readAt;
        return Task.FromResult(true);
    }

    public Task<string?> GetUserEmailAsync(Guid userId, CancellationToken cancellationToken)
    {
        emails.TryGetValue(userId, out var email);
        return Task.FromResult(email);
    }

    public Task<IReadOnlyList<Notification>> GetRetryCandidatesAsync(int maxRetryCount, DateTimeOffset notAfter, int limit, CancellationToken cancellationToken)
    {
        IReadOnlyList<Notification> rows = notifications
            .Where(notification =>
                notification.Channel == NotificationChannel.EMAIL &&
                notification.RetryCount < maxRetryCount &&
                notification.DeliveryStatus is DeliveryStatus.PENDING or DeliveryStatus.FAILED &&
                (notification.FailedAt is null || notification.FailedAt <= notAfter))
            .OrderBy(notification => notification.CreatedAt)
            .Take(limit)
            .ToList();

        return Task.FromResult(rows);
    }

    public Task UpdateDeliveryAsync(Guid notificationId, DeliveryStatus status, int retryCount, DateTimeOffset? sentAt, DateTimeOffset? failedAt, CancellationToken cancellationToken)
    {
        var notification = notifications.First(notification => notification.NotificationId == notificationId);
        notification.DeliveryStatus = status;
        notification.RetryCount = retryCount;
        notification.SentAt = sentAt;
        notification.FailedAt = failedAt;
        return Task.CompletedTask;
    }

    public Task<bool> ExistsRecentDuplicateAsync(
        Guid userId,
        NotificationEventType eventType,
        NotificationChannel channel,
        Guid? relatedTransactionId,
        Guid? relatedWalletProfileId,
        DateTimeOffset since,
        CancellationToken cancellationToken)
    {
        var duplicate = notifications.Any(notification =>
            notification.UserId == userId &&
            notification.EventType == eventType &&
            notification.Channel == channel &&
            notification.RelatedTransactionId == relatedTransactionId &&
            notification.RelatedWalletProfileId == relatedWalletProfileId &&
            notification.CreatedAt >= since);

        return Task.FromResult(duplicate);
    }
}
