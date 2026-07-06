using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Domain.Controls;

// FSR-6.6: raise alerts to Administrators on high-severity security events (audit chain
// verification failures, repeated auth failures, privilege-escalation attempts). Delivered
// as in-app + email notifications to every active administrator. Never throws into the caller.
public sealed class AdminAlertControl
{
    private readonly iUserAccountMapper userAccountMapper;
    private readonly iNotificationSender notification;
    private readonly ILogger<AdminAlertControl> logger;

    public AdminAlertControl(
        iUserAccountMapper userAccountMapper,
        iNotificationSender notification,
        ILogger<AdminAlertControl> logger)
    {
        this.userAccountMapper = userAccountMapper;
        this.notification = notification;
        this.logger = logger;
    }

    public async Task RaiseAsync(NotificationEventType eventType, string title, string message, CancellationToken cancellationToken)
    {
        try
        {
            var admins = (await userAccountMapper.GetAllAsync())
                .Where(u => u.Role == UserRole.ADMINISTRATOR && u.AccountStatus == AccountStatus.ACTIVE);
            foreach (var admin in admins)
            {
                await notification.SendInAppNotificationAsync(admin.UserId, eventType, title, message, cancellationToken);
                await notification.SendEmailNotificationAsync(admin.UserId, eventType, title, message, cancellationToken);
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to raise admin alert {EventType}.", eventType);
        }
    }
}
