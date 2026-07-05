using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Domain.Controls;

public interface INotificationSender
{
    Task SendInAppNotificationAsync(
        Guid userId,
        NotificationEventType eventType,
        string title,
        string message,
        CancellationToken cancellationToken);
}

public class NotificationControl : INotificationSender
{
    public Task SendInAppNotificationAsync(
        Guid userId,
        NotificationEventType eventType,
        string title,
        string message,
        CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }
}
