using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Data.UnitOfWork;
using AegisVault.Api.Domain.Entities.App;
using Microsoft.EntityFrameworkCore;

namespace AegisVault.Api.Data.Mappers.App;

<<<<<<< HEAD
public class NotificationMapper : iNotificationMapper
=======
public class NotificationMapper : INotificationMapper
>>>>>>> origin/dev
{
    private readonly AppDbContext db;

    public NotificationMapper(AppDbContext db)
    {
        this.db = db;
    }

    public async Task InsertAsync(Notification notification, CancellationToken cancellationToken)
    {
        db.Notifications.Add(notification);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Notification>> GetForUserAsync(Guid userId, int page, int pageSize, CancellationToken cancellationToken)
    {
        var skip = Math.Max(0, page - 1) * pageSize;
        return await db.Notifications
            .AsNoTracking()
            .Where(notification => notification.UserId == userId)
            .OrderByDescending(notification => notification.CreatedAt)
            .ThenByDescending(notification => notification.NotificationId)
            .Skip(skip)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
    }

    public Task<int> CountUnreadAsync(Guid userId, CancellationToken cancellationToken)
    {
        return db.Notifications
            .CountAsync(notification => notification.UserId == userId && notification.ReadAt == null, cancellationToken);
    }

    public async Task<bool> MarkReadAsync(Guid notificationId, Guid userId, DateTimeOffset readAt, CancellationToken cancellationToken)
    {
        var notification = await db.Notifications
            .FirstOrDefaultAsync(item => item.NotificationId == notificationId && item.UserId == userId, cancellationToken);

        if (notification is null)
        {
            return false;
        }

        notification.ReadAt ??= readAt;
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<IReadOnlyList<Notification>> GetRetryCandidatesAsync(int maxRetryCount, DateTimeOffset notAfter, int limit, CancellationToken cancellationToken)
    {
        return await db.Notifications
            .Where(notification => notification.Channel == NotificationChannel.EMAIL
                && notification.DeliveryStatus == DeliveryStatus.FAILED
                && notification.RetryCount < maxRetryCount
                && notification.CreatedAt <= notAfter)
            .OrderBy(notification => notification.CreatedAt)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public async Task UpdateDeliveryAsync(Guid notificationId, DeliveryStatus status, int retryCount, DateTimeOffset? sentAt, DateTimeOffset? failedAt, CancellationToken cancellationToken)
    {
        var notification = await db.Notifications
            .FirstAsync(item => item.NotificationId == notificationId, cancellationToken);

        notification.DeliveryStatus = status;
        notification.RetryCount = retryCount;
        notification.SentAt = sentAt;
        notification.FailedAt = failedAt;
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task<bool> ExistsRecentDuplicateAsync(Guid userId, NotificationEventType eventType, NotificationChannel channel, Guid? relatedTransactionId, Guid? relatedWalletProfileId, DateTimeOffset since, CancellationToken cancellationToken)
    {
        return db.Notifications.AnyAsync(notification =>
            notification.UserId == userId
            && notification.EventType == eventType
            && notification.Channel == channel
            && notification.RelatedTransactionId == relatedTransactionId
            && notification.RelatedWalletProfileId == relatedWalletProfileId
            && notification.CreatedAt >= since,
            cancellationToken);
    }
<<<<<<< HEAD

    public async Task<int> CountConsecutiveEmailFailuresAsync(Guid userId, CancellationToken cancellationToken)
    {
        var recent = await db.Notifications
            .AsNoTracking()
            .Where(n => n.UserId == userId && n.Channel == NotificationChannel.EMAIL)
            .OrderByDescending(n => n.CreatedAt)
            .Take(3)
            .Select(n => n.DeliveryStatus)
            .ToListAsync(cancellationToken);

        var consecutiveFailures = 0;
        foreach (var status in recent)
        {
            if (status == DeliveryStatus.FAILED) consecutiveFailures++;
            else break;
        }
        return consecutiveFailures;
    }    
=======
>>>>>>> origin/dev
}
