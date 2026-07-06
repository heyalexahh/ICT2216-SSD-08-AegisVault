using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using MimeKit;

namespace AegisVault.Api.Domain.Services;

// AWS SES delivery over SMTP. Configuration is read from IConfiguration under the "Email"
// section — host/port/username/password/from-address/from-name. Env-var form
// (Email__Host, Email__Password, ...) is what docker-compose.yml wires in, backed by .env.
//
// When Email:Host is empty (unconfigured), falls back to a log-only mode so local dev doesn't
// need real SES creds. This is the reason the code accepts an empty host without crashing —
// it is NOT a silent-failure design in production; production must set Email:Host.
public sealed class SesEmailClient : INotificationEmailClient
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<SesEmailClient> _logger;

    public SesEmailClient(IConfiguration configuration, ILogger<SesEmailClient> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    public async Task SendPasswordResetCodeAsync(string toEmail, string code, CancellationToken cancellationToken = default)
    {
        var host = _configuration["Email:Host"];
        var fromAddress = _configuration["Email:FromAddress"];

        if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(fromAddress))
        {
            _logger.LogWarning(
                "SMTP not configured; would have sent password reset code {Code} to {Email}. " +
                "Set Email:Host and Email:FromAddress to enable delivery.",
                code, toEmail);
            return;
        }

        var port = int.TryParse(_configuration["Email:Port"], out var p) ? p : 587;
        var username = _configuration["Email:Username"] ?? "";
        var password = _configuration["Email:Password"] ?? "";
        var fromName = _configuration["Email:FromName"] ?? "AegisVault";

        // Deep link into the SPA's verify page with the email pre-filled — the code itself is
        // deliberately NOT in the link (the user types it), so a leaked/forwarded email URL
        // alone can't advance the reset flow.
        var appBaseUrl = (_configuration["App:BaseUrl"] ?? "").TrimEnd('/');
        var linkParagraph = string.IsNullOrWhiteSpace(appBaseUrl)
            ? ""
            : $"To reset your password, open this link and enter the code:\n{appBaseUrl}/recover/verify?email={Uri.EscapeDataString(toEmail)}\n\n";

        var msg = new MimeMessage();
        msg.From.Add(new MailboxAddress(fromName, fromAddress));
        msg.To.Add(MailboxAddress.Parse(toEmail));
        msg.Subject = "AegisVault password reset code";
        msg.Body = new TextPart("plain")
        {
            Text =
                "Someone requested a password reset for your AegisVault account.\n\n" +
                $"Your recovery code is: {code}\n\n" +
                linkParagraph +
                "This code expires in 5 minutes and can only be used once. " +
                "If you didn't request this reset, you can safely ignore this email."
        };

        try
        {
            using var client = new SmtpClient();
            await client.ConnectAsync(host, port, SecureSocketOptions.StartTls, cancellationToken);
            if (!string.IsNullOrEmpty(username))
            {
                await client.AuthenticateAsync(username, password, cancellationToken);
            }
            await client.SendAsync(msg, cancellationToken);
            await client.DisconnectAsync(true, cancellationToken);
        }
        catch (Exception ex)
        {
            // Deliberately swallow — the caller must not learn whether delivery succeeded,
            // otherwise it becomes a channel for user enumeration or SMTP-status probing.
            _logger.LogError(ex, "Failed to send password reset email to {Email}", toEmail);
        }
    }
}
