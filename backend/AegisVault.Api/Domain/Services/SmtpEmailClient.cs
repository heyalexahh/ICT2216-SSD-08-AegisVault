using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using MimeKit;

namespace AegisVault.Api.Domain.Services;

// SMTP sender (gmail smtp here), config lives under the "Email" section / env vars.
// empty Email:Host = log-only mode so local dev doesn't need real creds
public sealed class SmtpEmailClient : iNotificationEmailClient
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<SmtpEmailClient> _logger;

    public SmtpEmailClient(IConfiguration configuration, ILogger<SmtpEmailClient> logger)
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
            // Never log the code — it is a live single-use credential. Anyone with log access
            // could otherwise complete an account takeover. Log only that delivery was skipped.
            _logger.LogWarning(
                "SMTP not configured; skipping password reset email to {Email}. " +
                "Set Email:Host and Email:FromAddress to enable delivery.",
                toEmail);
            return;
        }

        var port = int.TryParse(_configuration["Email:Port"], out var p) ? p : 587;
        var username = _configuration["Email:Username"] ?? "";
        var password = _configuration["Email:Password"] ?? "";
        var fromName = _configuration["Email:FromName"] ?? "AegisVault";

        // the link pre-fills the email but never contains the code, so a forwarded
        // URL alone can't advance the reset flow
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
            await DeliverAsync(msg, host, port, username, password, cancellationToken);
        }
        catch (Exception ex)
        {
            // swallow so callers can't tell if delivery worked (no enumeration channel).
            // NFR-2.3: one retry before giving up
            _logger.LogWarning(ex, "Password reset email to {Email} failed; retrying once.", toEmail);
            try
            {
                await DeliverAsync(msg, host, port, username, password, cancellationToken);
            }
            catch (Exception retryEx)
            {
                _logger.LogError(retryEx, "Failed to send password reset email to {Email}", toEmail);
            }
        }
    }

    public async Task<bool> SendSecurityAlertAsync(string toEmail, string subject, string body, CancellationToken cancellationToken = default)
    {
        var host = _configuration["Email:Host"];
        var fromAddress = _configuration["Email:FromAddress"];

        if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(fromAddress))
        {
            _logger.LogWarning(
                "SMTP not configured; would have sent security alert '{Subject}' to {Email}.",
                subject, toEmail);
            // log-only dev mode counts as delivered so local runs don't pile up FAILED rows
            return true;
        }

        var port = int.TryParse(_configuration["Email:Port"], out var p) ? p : 587;
        var username = _configuration["Email:Username"] ?? "";
        var password = _configuration["Email:Password"] ?? "";
        var fromName = _configuration["Email:FromName"] ?? "AegisVault";

        var msg = new MimeMessage();
        msg.From.Add(new MailboxAddress(fromName, fromAddress));
        msg.To.Add(MailboxAddress.Parse(toEmail));
        msg.Subject = subject;
        msg.Body = new TextPart("plain") { Text = body };

        try
        {
            await DeliverAsync(msg, host, port, username, password, cancellationToken);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send security alert '{Subject}' to {Email}", subject, toEmail);
            return false;
        }
    }

    private static async Task DeliverAsync(MimeMessage msg, string host, int port, string username, string password, CancellationToken cancellationToken)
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
}
