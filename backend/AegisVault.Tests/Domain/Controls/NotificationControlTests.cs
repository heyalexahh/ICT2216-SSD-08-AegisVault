using AegisVault.Api.Controllers;
using AegisVault.Api.Domain.Controls;
using AegisVault.Api.Domain.Entities.App;
using AegisVault.Api.Domain.Interfaces;
using AegisVault.Tests.Fakes;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace AegisVault.Tests.Domain.Controls;

public class NotificationControlTests
{
    private readonly FakeNotificationMapper mapper = new();
    private readonly FakeEmailSender emailSender = new();
    private readonly NotificationControl control;

    public NotificationControlTests()
    {
        control = new NotificationControl(mapper, new NotificationTemplateService(), emailSender);
    }

    [Fact]
    public async Task CreateWebNotificationUsesServerTemplateAndMarksSent()
    {
        var userId = Guid.NewGuid();
        var transactionId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");

        var id = await control.CreateNotificationAsync(
            new CreateNotificationRequest(userId, NotificationEventType.HIGH_RISK_TRANSACTION_DETECTED, NotificationChannel.WEB, "ignored-template", transactionId),
            CancellationToken.None);

        var notification = Assert.Single(mapper.Notifications);
        Assert.Equal(id, notification.NotificationId);
        Assert.Equal("High-risk transaction detected", notification.Title);
        Assert.Contains("aaaaaa...eeee", notification.MaskedMessage);
        Assert.DoesNotContain(transactionId.ToString(), notification.MaskedMessage);
        Assert.Equal(DeliveryStatus.SENT, notification.DeliveryStatus);
        Assert.NotNull(notification.SentAt);
    }

    [Fact]
    public async Task CurrentUserListAndCountsOnlyIncludeOwnedNotifications()
    {
        var owner = Guid.NewGuid();
        var otherUser = Guid.NewGuid();
        mapper.Seed(MakeNotification(owner, readAt: null, createdAt: DateTimeOffset.UtcNow.AddMinutes(-1)));
        mapper.Seed(MakeNotification(owner, readAt: DateTimeOffset.UtcNow, createdAt: DateTimeOffset.UtcNow.AddMinutes(-2)));
        mapper.Seed(MakeNotification(otherUser, readAt: null, createdAt: DateTimeOffset.UtcNow));

        var rows = await control.GetCurrentUserNotificationsAsync(owner, 1, 20, CancellationToken.None);
        var unread = await control.GetUnreadCountAsync(owner, CancellationToken.None);
        var total = await control.GetTotalCountAsync(owner, CancellationToken.None);

        Assert.Equal(2, rows.Count);
        Assert.All(rows, row => Assert.Equal(owner, row.UserId));
        Assert.Equal(1, unread);
        Assert.Equal(2, total);
    }

    [Fact]
    public async Task MarkReadRequiresNotificationOwner()
    {
        var owner = Guid.NewGuid();
        var otherUser = Guid.NewGuid();
        var notification = MakeNotification(owner);
        mapper.Seed(notification);

        var wrongUserResult = await control.MarkNotificationAsReadAsync(otherUser, notification.NotificationId, CancellationToken.None);
        var ownerResult = await control.MarkNotificationAsReadAsync(owner, notification.NotificationId, CancellationToken.None);

        Assert.False(wrongUserResult);
        Assert.True(ownerResult);
        Assert.NotNull(notification.ReadAt);
    }

    [Fact]
    public async Task InvalidPaginationIsRejected()
    {
        var userId = Guid.NewGuid();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            control.GetCurrentUserNotificationsAsync(userId, 0, 20, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            control.GetCurrentUserNotificationsAsync(userId, 1, 101, CancellationToken.None));
    }

    [Fact]
    public async Task EmailNotificationIsFailedWhenProviderDoesNotAcceptIt()
    {
        var userId = Guid.NewGuid();
        mapper.SeedEmail(userId, "alex@example.com");
        emailSender.ShouldSend = false;

        await control.CreateNotificationAsync(
            new CreateNotificationRequest(userId, NotificationEventType.PASSWORD_CHANGED, NotificationChannel.EMAIL, "ignored-template"),
            CancellationToken.None);

        var notification = Assert.Single(mapper.Notifications);
        Assert.Equal(DeliveryStatus.FAILED, notification.DeliveryStatus);
        Assert.Equal(2, notification.RetryCount);
        Assert.NotNull(notification.FailedAt);
        Assert.Null(notification.SentAt);
    }

    [Fact]
    public void TemplatesMaskSecretsAndLongIdentifiers()
    {
        var templates = new NotificationTemplateService();

        var sanitized = templates.Sanitize("password=abc123 jwt:token-value 0x1234567890abcdef");

        Assert.Contains("password=[redacted]", sanitized);
        Assert.Contains("jwt:[redacted]", sanitized);
        Assert.Contains("0x1234...cdef", sanitized);
        Assert.DoesNotContain("abc123", sanitized);
        Assert.DoesNotContain("token-value", sanitized);
    }

    [Fact]
    public void NotificationControllerDoesNotExposePublicSendEndpoint()
    {
        var postMethods = typeof(NotificationController)
            .GetMethods()
            .Where(method => method.GetCustomAttributes(typeof(HttpPostAttribute), inherit: true).Length > 0)
            .ToArray();

        Assert.Empty(postMethods);
    }

    private static Notification MakeNotification(Guid userId, DateTimeOffset? readAt = null, DateTimeOffset? createdAt = null)
    {
        return new Notification
        {
            NotificationId = Guid.NewGuid(),
            UserId = userId,
            EventType = NotificationEventType.LOGIN_FAILURE,
            Channel = NotificationChannel.WEB,
            Title = "Login failure detected",
            MaskedMessage = "A failed sign-in attempt was recorded for your account.",
            DeliveryStatus = DeliveryStatus.SENT,
            RetryCount = 0,
            CreatedAt = createdAt ?? DateTimeOffset.UtcNow,
            SentAt = createdAt ?? DateTimeOffset.UtcNow,
            ReadAt = readAt
        };
    }

    private sealed class FakeEmailSender : INotificationEmailSender
    {
        public bool ShouldSend { get; set; } = true;

        public Task<bool> TrySendAsync(string toEmail, string title, string maskedMessage, CancellationToken cancellationToken)
        {
            return Task.FromResult(ShouldSend);
        }
    }
}
