using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.App;
using AegisVault.Api.Domain.Services;

namespace AegisVault.Tests.Fakes;

// in-memory notification mapper so the tests don't need a database
public class FakeNotificationMapper : iNotificationMapper
{
    public List<Notification> Store { get; } = new();

    public Task InsertAsync(Notification notification, CancellationToken cancellationToken)
    {
        Store.Add(notification);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Notification>> GetForUserAsync(Guid userId, int page, int pageSize, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<Notification>>(Store
            .Where(n => n.UserId == userId)
            .OrderByDescending(n => n.CreatedAt)
            .Skip(Math.Max(0, page - 1) * pageSize)
            .Take(pageSize)
            .ToList());

    public Task<int> CountUnreadAsync(Guid userId, CancellationToken cancellationToken)
        => Task.FromResult(Store.Count(n => n.UserId == userId && n.ReadAt == null));

    public Task<bool> MarkReadAsync(Guid notificationId, Guid userId, DateTimeOffset readAt, CancellationToken cancellationToken)
    {
        var notification = Store.FirstOrDefault(n => n.NotificationId == notificationId && n.UserId == userId);
        if (notification is null) return Task.FromResult(false);
        notification.ReadAt ??= readAt;
        return Task.FromResult(true);
    }

    public Task<IReadOnlyList<Notification>> GetRetryCandidatesAsync(int maxRetryCount, DateTimeOffset notAfter, int limit, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<Notification>>(new List<Notification>());

    public Task UpdateDeliveryAsync(Guid notificationId, DeliveryStatus status, int retryCount, DateTimeOffset? sentAt, DateTimeOffset? failedAt, CancellationToken cancellationToken)
    {
        var notification = Store.First(n => n.NotificationId == notificationId);
        notification.DeliveryStatus = status;
        notification.RetryCount = retryCount;
        notification.SentAt = sentAt;
        notification.FailedAt = failedAt;
        return Task.CompletedTask;
    }

    public Task<int> CountConsecutiveEmailFailuresAsync(Guid userId, CancellationToken cancellationToken)
    {
        var recent = Store
            .Where(n => n.UserId == userId && n.Channel == NotificationChannel.EMAIL)
            .OrderByDescending(n => n.CreatedAt)
            .Take(3)
            .Select(n => n.DeliveryStatus)
            .ToList();

        var count = 0;
        foreach (var status in recent)
        {
            if (status == DeliveryStatus.FAILED) count++;
            else break;
        }
        return Task.FromResult(count);
    }

    public Task<bool> ExistsRecentDuplicateAsync(Guid userId, NotificationEventType eventType, NotificationChannel channel, Guid? relatedTransactionId, Guid? relatedWalletProfileId, DateTimeOffset since, CancellationToken cancellationToken)
        => Task.FromResult(false);
}

// scripted email transport, pops one result per send attempt (defaults to success)
public class FakeNotificationEmailClient : iNotificationEmailClient
{
    public Queue<bool> ScriptedResults { get; } = new();
    public int SendAttempts { get; private set; }

    public Task SendPasswordResetCodeAsync(string toEmail, string code, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task<bool> SendSecurityAlertAsync(string toEmail, string subject, string body, CancellationToken cancellationToken = default)
    {
        SendAttempts++;
        return Task.FromResult(ScriptedResults.Count > 0 ? ScriptedResults.Dequeue() : true);
    }
}
