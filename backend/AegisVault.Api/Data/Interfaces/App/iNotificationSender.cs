using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Domain.Controls;

public interface iNotificationSender
{
    Task SendInAppNotificationAsync(
        Guid userId,
        NotificationEventType eventType,
        string title,
        string message,
        CancellationToken cancellationToken);

    // FR-5.3: security events also go out by email, one retry (NFR-2.3), delivery state on the row
    Task SendEmailNotificationAsync(
        Guid userId,
        NotificationEventType eventType,
        string title,
        string message,
        CancellationToken cancellationToken);
}
