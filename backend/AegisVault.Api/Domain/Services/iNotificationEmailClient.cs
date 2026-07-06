namespace AegisVault.Api.Domain.Services;

// interface for outbound email so the provider can be swapped without touching callers
public interface iNotificationEmailClient
{
    // no result on purpose, callers shouldn't learn whether delivery worked (enumeration risk)
    Task SendPasswordResetCodeAsync(string toEmail, string code, CancellationToken cancellationToken = default);

    // FR-5.3: security-event email. bool is ok here since the recipient is already
    // authenticated, NotificationControl uses it for delivery status + the NFR-2.3 retry
    Task<bool> SendSecurityAlertAsync(string toEmail, string subject, string body, CancellationToken cancellationToken = default);
}
