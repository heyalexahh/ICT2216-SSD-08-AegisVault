using AegisVault.Api.Domain.Controls;
using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Tests.Fakes;

// Captures notification-sender calls so tests can assert what (and what NOT) was sent.
public class RecordingNotificationSender : iNotificationSender
{
    public record Sent(Guid UserId, NotificationEventType EventType, string Title, string Message);

    public List<Sent> InApp { get; } = new();
    public List<Sent> Emails { get; } = new();

    public Task SendInAppNotificationAsync(Guid userId, NotificationEventType eventType, string title, string message, CancellationToken cancellationToken)
    {
        InApp.Add(new Sent(userId, eventType, title, message));
        return Task.CompletedTask;
    }

    public Task SendEmailNotificationAsync(Guid userId, NotificationEventType eventType, string title, string message, CancellationToken cancellationToken)
    {
        Emails.Add(new Sent(userId, eventType, title, message));
        return Task.CompletedTask;
    }
}
