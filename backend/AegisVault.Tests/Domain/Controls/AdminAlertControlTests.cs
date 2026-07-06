using AegisVault.Api.Domain.Controls;
using AegisVault.Api.Domain.Entities.App;
using AegisVault.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AegisVault.Tests.Domain.Controls;

// FSR-6.6: high-severity security events raise alerts to administrators (in-app + email).
// Alerts target only active administrators and must never throw back into the caller.
public class AdminAlertControlTests
{
    private readonly FakeUserAccountMapper _accounts = new();
    private readonly RecordingNotificationSender _notifications = new();

    private AdminAlertControl CreateControl()
        => new(_accounts, _notifications, NullLogger<AdminAlertControl>.Instance);

    private Guid SeedAccount(UserRole role, AccountStatus status = AccountStatus.ACTIVE)
    {
        var userId = Guid.NewGuid();
        _accounts.Seed(new UserAccount
        {
            UserId = userId,
            Email = $"{role}-{userId:N}@aegis.local",
            Role = role,
            AccountStatus = status,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        });
        return userId;
    }

    [Fact]
    public async Task RaiseAsync_NotifiesOnlyActiveAdministrators()
    {
        var activeAdmin = SeedAccount(UserRole.ADMINISTRATOR);
        SeedAccount(UserRole.ADMINISTRATOR, AccountStatus.DISABLED); // inactive admin -> skipped
        SeedAccount(UserRole.USER);                                  // non-admin -> skipped
        SeedAccount(UserRole.AUDITOR);                               // non-admin -> skipped

        await CreateControl().RaiseAsync(NotificationEventType.SECURITY_ALERT, "Chain failure", "Audit chain verification failed.", CancellationToken.None);

        var inApp = Assert.Single(_notifications.InApp);
        Assert.Equal(activeAdmin, inApp.UserId);
        var email = Assert.Single(_notifications.Emails);
        Assert.Equal(activeAdmin, email.UserId);
    }

    [Fact]
    public async Task RaiseAsync_NoAdministrators_SendsNothing()
    {
        SeedAccount(UserRole.USER);

        await CreateControl().RaiseAsync(NotificationEventType.SECURITY_ALERT, "t", "m", CancellationToken.None);

        Assert.Empty(_notifications.InApp);
        Assert.Empty(_notifications.Emails);
    }

    [Fact]
    public async Task RaiseAsync_NotificationFailure_DoesNotPropagate()
    {
        SeedAccount(UserRole.ADMINISTRATOR);
        var control = new AdminAlertControl(_accounts, new ThrowingNotificationSender(), NullLogger<AdminAlertControl>.Instance);

        // Must complete without throwing even though delivery fails.
        await control.RaiseAsync(NotificationEventType.SECURITY_ALERT, "t", "m", CancellationToken.None);
    }

    private sealed class ThrowingNotificationSender : iNotificationSender
    {
        public Task SendInAppNotificationAsync(Guid userId, NotificationEventType eventType, string title, string message, CancellationToken cancellationToken)
            => throw new InvalidOperationException("delivery down");

        public Task SendEmailNotificationAsync(Guid userId, NotificationEventType eventType, string title, string message, CancellationToken cancellationToken)
            => throw new InvalidOperationException("delivery down");
    }
}
