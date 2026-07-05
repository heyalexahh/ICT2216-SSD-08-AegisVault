using System.Text.RegularExpressions;
using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.App;
using AegisVault.Api.Domain.Interfaces;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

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

public interface INotificationEmailSender
{
    Task<bool> TrySendAsync(string toEmail, string title, string maskedMessage, CancellationToken cancellationToken);
}

public class NotificationControl : INotificationSender, iNotification
{
    private const int MaxPageSize = 100;
    private const int DuplicateWindowMinutes = 5;
    private const int MaxEmailAttempts = 2;

    private readonly INotificationMapper mapper;
    private readonly NotificationTemplateService templates;
    private readonly INotificationEmailSender emailSender;

    public NotificationControl(
        INotificationMapper mapper,
        NotificationTemplateService templates,
        INotificationEmailSender emailSender)
    {
        this.mapper = mapper;
        this.templates = templates;
        this.emailSender = emailSender;
    }

    public Task SendInAppNotificationAsync(
        Guid userId,
        NotificationEventType eventType,
        string title,
        string message,
        CancellationToken cancellationToken)
    {
        // Integration point for teammate services. Title/message are intentionally
        // not trusted for rendered content; server templates decide final text.
        return CreateNotificationAsync(new CreateNotificationRequest(userId, eventType, NotificationChannel.WEB, eventType.ToString()), cancellationToken);
    }

    public async Task<Guid> CreateNotificationAsync(CreateNotificationRequest request, CancellationToken cancellationToken)
    {
        var channel = request.Channel;
        var now = DateTimeOffset.UtcNow;
        var duplicate = await mapper.ExistsRecentDuplicateAsync(
            request.UserId,
            request.EventType,
            channel,
            request.RelatedTransactionId,
            request.RelatedWalletProfileId,
            now.AddMinutes(-DuplicateWindowMinutes),
            cancellationToken);

        if (duplicate)
        {
            return Guid.Empty;
        }

        var content = templates.Build(request.EventType, request.RelatedTransactionId, request.RelatedWalletProfileId);
        var notification = new Notification
        {
            NotificationId = Guid.NewGuid(),
            UserId = request.UserId,
            RelatedTransactionId = request.RelatedTransactionId,
            RelatedWalletProfileId = request.RelatedWalletProfileId,
            EventType = request.EventType,
            Channel = channel,
            Title = content.Title,
            MaskedMessage = content.Message,
            DeliveryStatus = channel == NotificationChannel.WEB ? DeliveryStatus.SENT : DeliveryStatus.PENDING,
            RetryCount = 0,
            CreatedAt = now,
            SentAt = channel == NotificationChannel.WEB ? now : null,
            FailedAt = null,
            ReadAt = null
        };

        await mapper.InsertAsync(notification, cancellationToken);

        if (channel == NotificationChannel.EMAIL)
        {
            await DeliverEmailAsync(notification, cancellationToken);
        }

        return notification.NotificationId;
    }

    public Task<IReadOnlyList<Notification>> GetCurrentUserNotificationsAsync(Guid currentUserId, int page, int pageSize, CancellationToken cancellationToken)
    {
        ValidatePagination(page, pageSize);
        return mapper.GetForUserAsync(currentUserId, page, Math.Min(pageSize, MaxPageSize), cancellationToken);
    }

    public Task<int> GetUnreadCountAsync(Guid currentUserId, CancellationToken cancellationToken)
    {
        return mapper.CountUnreadAsync(currentUserId, cancellationToken);
    }

    public Task<int> GetTotalCountAsync(Guid currentUserId, CancellationToken cancellationToken)
    {
        return mapper.CountForUserAsync(currentUserId, cancellationToken);
    }

    public Task<bool> MarkNotificationAsReadAsync(Guid currentUserId, Guid notificationId, CancellationToken cancellationToken)
    {
        return mapper.MarkReadAsync(notificationId, currentUserId, DateTimeOffset.UtcNow, cancellationToken);
    }

    public async Task RetryEmailNotificationsAsync(CancellationToken cancellationToken)
    {
        var candidates = await mapper.GetRetryCandidatesAsync(MaxEmailAttempts, DateTimeOffset.UtcNow, 50, cancellationToken);
        foreach (var notification in candidates)
        {
            await DeliverEmailAsync(notification, cancellationToken);
        }
    }

    private async Task DeliverEmailAsync(Notification notification, CancellationToken cancellationToken)
    {
        var email = await mapper.GetUserEmailAsync(notification.UserId, cancellationToken);
        var retryCount = notification.RetryCount;
        var sent = false;

        while (!sent && retryCount < MaxEmailAttempts)
        {
            retryCount++;
            sent = !string.IsNullOrWhiteSpace(email)
                && await emailSender.TrySendAsync(email, notification.Title ?? "AegisVault notification", notification.MaskedMessage ?? "A security notification was generated.", cancellationToken);
        }

        var now = DateTimeOffset.UtcNow;
        await mapper.UpdateDeliveryAsync(
            notification.NotificationId,
            sent ? DeliveryStatus.SENT : DeliveryStatus.FAILED,
            retryCount,
            sent ? now : null,
            sent ? null : now,
            cancellationToken);
    }

    private static void ValidatePagination(int page, int pageSize)
    {
        if (page < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(page), "Page must be 1 or greater.");
        }

        if (pageSize < 1 || pageSize > MaxPageSize)
        {
            throw new ArgumentOutOfRangeException(nameof(pageSize), $"Page size must be between 1 and {MaxPageSize}.");
        }
    }
}

public sealed record NotificationTemplate(string Title, string Message);

public class NotificationTemplateService
{
    private static readonly Regex WalletOrHashRegex = new(@"0x[a-fA-F0-9]{10,}", RegexOptions.Compiled);
    private static readonly Regex SecretKeywordRegex = new(@"(?i)\b(password|password_hash|totp|backup code|recovery code|jwt|session token|private key|secret)\b\s*[:=]\s*\S+", RegexOptions.Compiled);

    public NotificationTemplate Build(NotificationEventType eventType, Guid? relatedTransactionId = null, Guid? relatedWalletProfileId = null)
    {
        var transactionRef = relatedTransactionId is null ? "the transaction" : $"transaction {MaskIdentifier(relatedTransactionId.Value.ToString())}";
        var walletRef = relatedWalletProfileId is null ? "your wallet" : $"wallet {MaskIdentifier(relatedWalletProfileId.Value.ToString())}";

        var template = eventType switch
        {
            NotificationEventType.TRUSTED_RECIPIENT_ADDED => new NotificationTemplate("Trusted recipient added", "A trusted recipient was added to your account."),
            NotificationEventType.TRUSTED_RECIPIENT_REMOVED => new NotificationTemplate("Trusted recipient removed", "A trusted recipient was removed from your account."),
            NotificationEventType.ACCOUNT_RECOVERY or NotificationEventType.ACCOUNT_RECOVERY_COMPLETED => new NotificationTemplate("Account recovery completed", "Account recovery was completed. Previous sessions may have been revoked."),
            NotificationEventType.PASSWORD_CHANGED => new NotificationTemplate("Password changed", "Your account password was changed."),
            NotificationEventType.TOTP_REGENERATED or NotificationEventType.TOTP_CHANGED => new NotificationTemplate("Two-factor settings changed", "Your two-factor authentication configuration was changed."),
            NotificationEventType.HIGH_RISK_TRANSACTION or NotificationEventType.HIGH_RISK_TRANSACTION_DETECTED => new NotificationTemplate("High-risk transaction detected", $"{transactionRef} requires additional review."),
            NotificationEventType.TRANSACTION_APPROVED or NotificationEventType.HIGH_RISK_TRANSACTION_APPROVED => new NotificationTemplate("High-risk transaction approved", $"{transactionRef} was approved after verification."),
            NotificationEventType.HIGH_RISK_TRANSACTION_REJECTED => new NotificationTemplate("High-risk transaction rejected", $"{transactionRef} was rejected after review."),
            NotificationEventType.TRANSACTION_SUBMITTED => new NotificationTemplate("Transaction submitted", $"{transactionRef} was submitted."),
            NotificationEventType.WALLET_VERIFIED => new NotificationTemplate("Wallet verified", $"{walletRef} ownership was verified."),
            NotificationEventType.LOGIN_FAILURE => new NotificationTemplate("Login failure detected", "A failed sign-in attempt was recorded for your account."),
            NotificationEventType.RISK_PARAMETER_UPDATED => new NotificationTemplate("Risk settings updated", "Risk parameters affecting transaction review were updated."),
            NotificationEventType.AUDIT_VERIFICATION_FAILED => new NotificationTemplate("Audit verification failed", "An audit chain verification completed with an integrity issue."),
            NotificationEventType.AUDIT_VERIFICATION_COMPLETED => new NotificationTemplate("Audit verification completed", "Audit chain verification completed successfully."),
            _ => new NotificationTemplate("Security notification", "A security-relevant event was recorded.")
        };

        return new NotificationTemplate(Sanitize(template.Title), Sanitize(template.Message));
    }

    public string Sanitize(string value)
    {
        var masked = WalletOrHashRegex.Replace(value, match => MaskIdentifier(match.Value));
        return SecretKeywordRegex.Replace(masked, match =>
        {
            var separator = match.Value.Contains('=') ? "=" : ":";
            var key = match.Value.Split([':', '='], 2)[0].Trim();
            return $"{key}{separator}[redacted]";
        });
    }

    public string MaskIdentifier(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length <= 12)
        {
            return value;
        }

        return $"{value[..6]}...{value[^4..]}";
    }
}

public class SmtpNotificationEmailSender : INotificationEmailSender
{
    private readonly IConfiguration configuration;
    private readonly ILogger<SmtpNotificationEmailSender> logger;

    public SmtpNotificationEmailSender(IConfiguration configuration, ILogger<SmtpNotificationEmailSender> logger)
    {
        this.configuration = configuration;
        this.logger = logger;
    }

    public async Task<bool> TrySendAsync(string toEmail, string title, string maskedMessage, CancellationToken cancellationToken)
    {
        var host = configuration["Email:Host"];
        var fromAddress = configuration["Email:FromAddress"];
        if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(fromAddress))
        {
            logger.LogInformation("Notification email not sent because SMTP is not configured. Delivery will be marked failed for {Email}.", toEmail);
            return false;
        }

        var port = int.TryParse(configuration["Email:Port"], out var parsedPort) ? parsedPort : 587;
        var username = configuration["Email:Username"] ?? "";
        var password = configuration["Email:Password"] ?? "";
        var fromName = configuration["Email:FromName"] ?? "AegisVault";

        try
        {
            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(fromName, fromAddress));
            message.To.Add(MailboxAddress.Parse(toEmail));
            message.Subject = title;
            message.Body = new TextPart("plain") { Text = maskedMessage };

            using var client = new SmtpClient();
            await client.ConnectAsync(host, port, SecureSocketOptions.StartTlsWhenAvailable, cancellationToken);
            if (!string.IsNullOrWhiteSpace(username))
            {
                await client.AuthenticateAsync(username, password, cancellationToken);
            }

            await client.SendAsync(message, cancellationToken);
            await client.DisconnectAsync(true, cancellationToken);
            return true;
        }
        catch (Exception ex) when (ex is SmtpCommandException or SmtpProtocolException or IOException)
        {
            logger.LogWarning(ex, "Notification email delivery failed for {Email}.", toEmail);
            return false;
        }
    }
}
