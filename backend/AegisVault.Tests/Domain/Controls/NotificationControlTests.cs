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
}
