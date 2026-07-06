using AegisVault.Api.Domain.Controls;
using AegisVault.Api.Domain.Entities.App;
using AegisVault.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AegisVault.Tests.Domain.Controls;

// FR-5.2: in-app notifications persist. FR-5.3 / NFR-2.3: emails retry once before FAILED
public class NotificationControlTests
{
    private readonly FakeNotificationMapper _notifications = new();
    private readonly FakeUserAccountMapper _accounts = new();
    private readonly FakeNotificationEmailClient _email = new();

    private NotificationControl CreateControl()
        => new(_notifications, _accounts, _email, NullLogger<NotificationControl>.Instance);

    private Guid SeedUser()
    {
        var userId = Guid.NewGuid();
        _accounts.Seed(new UserAccount
        {
            UserId = userId,
            Email = "user@aegis.local",
            DisplayName = "User",
            Role = UserRole.USER,
            AccountStatus = AccountStatus.ACTIVE,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        });
        return userId;
    }

    [Fact]
    public async Task InAppNotificationIsPersistedAndReadable()
    {
        var control = CreateControl();
        var userId = SeedUser();

        await control.SendInAppNotificationAsync(userId, NotificationEventType.TRANSACTION_SUBMITTED, "Submitted", "Your transaction was submitted.", CancellationToken.None);

        var list = await control.GetCurrentUserNotificationsAsync(userId, 1, 20, CancellationToken.None);
        var notification = Assert.Single(list);
        Assert.Equal(NotificationChannel.WEB, notification.Channel);
        Assert.Equal(DeliveryStatus.SENT, notification.DeliveryStatus);
        Assert.Equal(1, await control.GetUnreadCountAsync(userId, CancellationToken.None));

        Assert.True(await control.MarkNotificationAsReadAsync(userId, notification.NotificationId, CancellationToken.None));
        Assert.Equal(0, await control.GetUnreadCountAsync(userId, CancellationToken.None));
    }

    [Fact]
    public async Task EmailNotificationRetriesOnceThenSucceeds()
    {
        var control = CreateControl();
        var userId = SeedUser();
        _email.ScriptedResults.Enqueue(false);
        _email.ScriptedResults.Enqueue(true);

        await control.SendEmailNotificationAsync(userId, NotificationEventType.TRUSTED_RECIPIENT_ADDED, "New recipient", "A recipient was added.", CancellationToken.None);

        Assert.Equal(2, _email.SendAttempts);
        var notification = Assert.Single(_notifications.Store);
        Assert.Equal(DeliveryStatus.SENT, notification.DeliveryStatus);
        Assert.Equal(1, notification.RetryCount);
    }

    [Fact]
    public async Task EmailNotificationMarkedFailedAfterRetryExhausted()
    {
        var control = CreateControl();
        var userId = SeedUser();
        _email.ScriptedResults.Enqueue(false);
        _email.ScriptedResults.Enqueue(false);

        await control.SendEmailNotificationAsync(userId, NotificationEventType.ACCOUNT_RECOVERY, "Recovery", "Your password was reset.", CancellationToken.None);

        Assert.Equal(2, _email.SendAttempts);
        var notification = Assert.Single(_notifications.Store);
        Assert.Equal(DeliveryStatus.FAILED, notification.DeliveryStatus);
        Assert.NotNull(notification.FailedAt);
    }

    // SFR-5.3: stop delivering to an address that has failed 3 times in a row.
    private void SeedEmail(Guid userId, DeliveryStatus status, DateTimeOffset createdAt)
        => _notifications.Store.Add(new Notification
        {
            NotificationId = Guid.NewGuid(),
            UserId = userId,
            EventType = NotificationEventType.ACCOUNT_RECOVERY,
            Channel = NotificationChannel.EMAIL,
            DeliveryStatus = status,
            CreatedAt = createdAt,
        });

    [Fact]
    public async Task EmailNotification_ThreeConsecutiveFailures_IsSuppressed()
    {
        var control = CreateControl();
        var userId = SeedUser();
        var now = DateTimeOffset.UtcNow;
        SeedEmail(userId, DeliveryStatus.FAILED, now.AddMinutes(-3));
        SeedEmail(userId, DeliveryStatus.FAILED, now.AddMinutes(-2));
        SeedEmail(userId, DeliveryStatus.FAILED, now.AddMinutes(-1));

        await control.SendEmailNotificationAsync(userId, NotificationEventType.TRUSTED_RECIPIENT_ADDED, "New recipient", "A recipient was added.", CancellationToken.None);

        // No send attempt and no new row once the address is at 3 consecutive failures.
        Assert.Equal(0, _email.SendAttempts);
        Assert.Equal(3, _notifications.Store.Count);
    }

    [Fact]
    public async Task EmailNotification_TwoConsecutiveFailures_StillDelivers()
    {
        var control = CreateControl();
        var userId = SeedUser();
        var now = DateTimeOffset.UtcNow;
        SeedEmail(userId, DeliveryStatus.FAILED, now.AddMinutes(-2));
        SeedEmail(userId, DeliveryStatus.FAILED, now.AddMinutes(-1));
        _email.ScriptedResults.Enqueue(true);

        await control.SendEmailNotificationAsync(userId, NotificationEventType.TRUSTED_RECIPIENT_ADDED, "New recipient", "A recipient was added.", CancellationToken.None);

        Assert.True(_email.SendAttempts >= 1);
        Assert.Contains(_notifications.Store, n => n.Channel == NotificationChannel.EMAIL && n.DeliveryStatus == DeliveryStatus.SENT);
    }

    [Fact]
    public async Task EmailNotification_RecentSuccessBreaksFailureStreak_StillDelivers()
    {
        var control = CreateControl();
        var userId = SeedUser();
        var now = DateTimeOffset.UtcNow;
        SeedEmail(userId, DeliveryStatus.FAILED, now.AddMinutes(-3));
        SeedEmail(userId, DeliveryStatus.FAILED, now.AddMinutes(-2));
        SeedEmail(userId, DeliveryStatus.SENT, now.AddMinutes(-1)); // most recent success resets the streak
        _email.ScriptedResults.Enqueue(true);

        await control.SendEmailNotificationAsync(userId, NotificationEventType.TRUSTED_RECIPIENT_ADDED, "New recipient", "A recipient was added.", CancellationToken.None);

        Assert.True(_email.SendAttempts >= 1);
    }
}
