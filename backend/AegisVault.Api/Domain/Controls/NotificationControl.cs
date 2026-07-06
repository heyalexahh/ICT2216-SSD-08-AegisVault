<<<<<<< HEAD
using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.App;
using AegisVault.Api.Domain.Interfaces;
using AegisVault.Api.Domain.Services;

namespace AegisVault.Api.Domain.Controls;

public interface iNotificationSender
=======
using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Domain.Controls;

public interface INotificationSender
>>>>>>> origin/dev
{
    Task SendInAppNotificationAsync(
        Guid userId,
        NotificationEventType eventType,
        string title,
        string message,
        CancellationToken cancellationToken);
<<<<<<< HEAD

    // FR-5.3: security events also go out by email, one retry (NFR-2.3), delivery state on the row
    Task SendEmailNotificationAsync(
        Guid userId,
        NotificationEventType eventType,
        string title,
        string message,
        CancellationToken cancellationToken);
}

// FR-5.2: in-app notifications; FR-5.3: security emails with a single retry
public class NotificationControl : iNotificationSender, iNotification
{
    private const int MaxEmailRetries = 1;

    private readonly iNotificationMapper notificationMapper;
    private readonly iUserAccountMapper userAccountMapper;
    private readonly iNotificationEmailClient emailClient;
    private readonly ILogger<NotificationControl> logger;

    public NotificationControl(
        iNotificationMapper notificationMapper,
        iUserAccountMapper userAccountMapper,
        iNotificationEmailClient emailClient,
        ILogger<NotificationControl> logger)
    {
        this.notificationMapper = notificationMapper;
        this.userAccountMapper = userAccountMapper;
        this.emailClient = emailClient;
        this.logger = logger;
    }

    public async Task SendInAppNotificationAsync(
=======
}

public class NotificationControl : INotificationSender
{
    public Task SendInAppNotificationAsync(
>>>>>>> origin/dev
        Guid userId,
        NotificationEventType eventType,
        string title,
        string message,
        CancellationToken cancellationToken)
    {
<<<<<<< HEAD
        try
        {
            var now = DateTimeOffset.UtcNow;
            await notificationMapper.InsertAsync(new Notification
            {
                NotificationId = Guid.NewGuid(),
                UserId = userId,
                EventType = eventType,
                Channel = NotificationChannel.WEB,
                Title = title,
                MaskedMessage = message,
                DeliveryStatus = DeliveryStatus.SENT,
                RetryCount = 0,
                CreatedAt = now,
                SentAt = now,
            }, cancellationToken);
        }
        catch (Exception ex)
        {
            // a failed notification must not break the business op that triggered it
            logger.LogError(ex, "Failed to persist in-app notification {EventType} for user {UserId}.", eventType, userId);
        }
    }

    public async Task SendEmailNotificationAsync(
        Guid userId,
        NotificationEventType eventType,
        string title,
        string message,
        CancellationToken cancellationToken)
    {
        try
        {
            var user = await userAccountMapper.FindByIdAsync(userId);
            if (user is null) return;

            // SFR-5.3: suppress delivery to addresses with 3+ consecutive failures
            var consecutiveFailures = await notificationMapper.CountConsecutiveEmailFailuresAsync(userId, cancellationToken);
            if (consecutiveFailures >= 3)
            {
                logger.LogWarning("Suppressing email to user {UserId}: {Count} consecutive delivery failures.", userId, consecutiveFailures);
                return;
            }
            
            var now = DateTimeOffset.UtcNow;
            var notification = new Notification
            {
                NotificationId = Guid.NewGuid(),
                UserId = userId,
                EventType = eventType,
                Channel = NotificationChannel.EMAIL,
                Title = title,
                MaskedMessage = message,
                DeliveryStatus = DeliveryStatus.PENDING,
                RetryCount = 0,
                CreatedAt = now,
            };
            await notificationMapper.InsertAsync(notification, cancellationToken);

            // NFR-2.3: retry once before marking FAILED
            var attempts = 0;
            var sent = false;
            while (!sent && attempts <= MaxEmailRetries)
            {
                attempts++;
                sent = await emailClient.SendSecurityAlertAsync(user.Email, title, message, cancellationToken);
            }

            await notificationMapper.UpdateDeliveryAsync(
                notification.NotificationId,
                sent ? DeliveryStatus.SENT : DeliveryStatus.FAILED,
                attempts - 1,
                sent ? DateTimeOffset.UtcNow : null,
                sent ? null : DateTimeOffset.UtcNow,
                cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to send email notification {EventType} for user {UserId}.", eventType, userId);
        }
    }

    public async Task<Guid> CreateNotificationAsync(CreateNotificationRequest request, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var notification = new Notification
        {
            NotificationId = Guid.NewGuid(),
            UserId = request.UserId,
            EventType = request.EventType,
            Channel = request.Channel,
            Title = request.TemplateCode,
            RelatedTransactionId = request.RelatedTransactionId,
            RelatedWalletProfileId = request.RelatedWalletProfileId,
            DeliveryStatus = request.Channel == NotificationChannel.WEB ? DeliveryStatus.SENT : DeliveryStatus.PENDING,
            RetryCount = 0,
            CreatedAt = now,
            SentAt = request.Channel == NotificationChannel.WEB ? now : null,
        };
        await notificationMapper.InsertAsync(notification, cancellationToken);
        return notification.NotificationId;
    }

    public Task<IReadOnlyList<Notification>> GetCurrentUserNotificationsAsync(Guid currentUserId, int page, int pageSize, CancellationToken cancellationToken)
    {
        return notificationMapper.GetForUserAsync(currentUserId, Math.Max(1, page), Math.Clamp(pageSize, 1, 100), cancellationToken);
    }

    public Task<int> GetUnreadCountAsync(Guid currentUserId, CancellationToken cancellationToken)
    {
        return notificationMapper.CountUnreadAsync(currentUserId, cancellationToken);
    }

    public Task<bool> MarkNotificationAsReadAsync(Guid currentUserId, Guid notificationId, CancellationToken cancellationToken)
    {
        return notificationMapper.MarkReadAsync(notificationId, currentUserId, DateTimeOffset.UtcNow, cancellationToken);
=======
        return Task.CompletedTask;
>>>>>>> origin/dev
    }
}
