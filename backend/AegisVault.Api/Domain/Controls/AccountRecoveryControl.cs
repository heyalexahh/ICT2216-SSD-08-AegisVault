using System;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.App;
using BCrypt.Net;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using MimeKit;

namespace AegisVault.Api.Services.App
{
    public class AccountRecoveryControl
    {
        private readonly IAccountRecoveryMapper _recoveryMapper;
        private readonly IUserAccountMapper _userAccountMapper;
        private readonly IUserCredentialMapper _credentialMapper;
        private readonly ISessionMapper _sessionMapper;
        private readonly IConfiguration _configuration;
        private readonly ILogger<AccountRecoveryControl> _logger;

        public AccountRecoveryControl(
            IAccountRecoveryMapper recoveryMapper,
            IUserAccountMapper userAccountMapper,
            IUserCredentialMapper credentialMapper,
            ISessionMapper sessionMapper,
            IConfiguration configuration,
            ILogger<AccountRecoveryControl> logger)
        {
            _recoveryMapper = recoveryMapper;
            _userAccountMapper = userAccountMapper;
            _credentialMapper = credentialMapper;
            _sessionMapper = sessionMapper;
            _configuration = configuration;
            _logger = logger;
        }

        // 1. Initiate a password reset. Does not reveal whether the account exists.
        public async Task InitiatePasswordResetAsync(string email)
        {
            var user = await _userAccountMapper.FindByUsernameAsync(email);
            if (user == null) return;

            string rawCode = GenerateNumericCode(6);
            string codeHash = HashToken(rawCode);

            var recoveryCode = new RecoveryCode
            {
                RecoveryCodeId = Guid.NewGuid(),
                UserId = user.UserId,
                CodeType = RecoveryCodeType.EMAIL_OTP,
                CodeHash = codeHash,
                CreatedAt = DateTimeOffset.UtcNow,
                ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(15),
                ConsumedAt = null
            };

            await _recoveryMapper.InsertRecoveryCodeAsync(recoveryCode);

            await SendPasswordResetEmailAsync(email, rawCode);
        }

        // 2. Verify a reset code belongs to the given email and is still valid. Does not consume.
        public async Task<bool> VerifyResetCodeAsync(string email, string code)
        {
            var user = await _userAccountMapper.FindByUsernameAsync(email);
            if (user == null) return false;

            string codeHash = HashToken(code);
            var record = await _recoveryMapper.FindRecoveryCodeAsync(codeHash);

            if (record == null || record.UserId != user.UserId) return false;
            if (record.ExpiresAt < DateTimeOffset.UtcNow) return false;
            if (record.ConsumedAt != null) return false;

            return true;
        }

        // 3. Reset the password directly without the old password.
        public async Task<bool> ResetPasswordAsync(string email, string code, string newPassword)
        {
            var user = await _userAccountMapper.FindByUsernameAsync(email);
            if (user == null) return false;

            string codeHash = HashToken(code);
            var record = await _recoveryMapper.FindRecoveryCodeAsync(codeHash);

            if (record == null || record.UserId != user.UserId) return false;
            if (record.ExpiresAt < DateTimeOffset.UtcNow) return false;
            if (record.ConsumedAt != null) return false;

            string newPasswordHash = BCrypt.Net.BCrypt.HashPassword(newPassword);
            await _credentialMapper.UpdatePasswordHashAsync(user.UserId, newPasswordHash);
            await _recoveryMapper.UpdateRecoveryCodeStatusAsync(record.RecoveryCodeId, true);
            // SFR-1.12: invalidate every active session for this user so an attacker who was
            // already inside gets kicked out immediately alongside the credential reset.
            await _sessionMapper.RevokeAllForUserAsync(user.UserId);
            return true;
        }

        // Sends the reset code via SMTP (AWS SES SMTP or any RFC-compliant SMTP host).
        // Falls back to a server-side log warning when Email:Host is empty — useful for local dev
        // without touching a real SMTP provider.
        private async Task SendPasswordResetEmailAsync(string toEmail, string code)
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

            var msg = new MimeMessage();
            msg.From.Add(new MailboxAddress(fromName, fromAddress));
            msg.To.Add(MailboxAddress.Parse(toEmail));
            msg.Subject = "AegisVault password reset code";
            msg.Body = new TextPart("plain")
            {
                Text =
                    "Someone requested a password reset for your AegisVault account.\n\n" +
                    $"Your recovery code is: {code}\n\n" +
                    "This code expires in 15 minutes and can only be used once. " +
                    "If you didn't request this reset, you can safely ignore this email."
            };

            try
            {
                using var client = new SmtpClient();
                await client.ConnectAsync(host, port, SecureSocketOptions.StartTls);
                if (!string.IsNullOrEmpty(username))
                {
                    await client.AuthenticateAsync(username, password);
                }
                await client.SendAsync(msg);
                await client.DisconnectAsync(true);
            }
            catch (Exception ex)
            {
                // Deliberately swallow — the caller must not learn whether delivery succeeded,
                // otherwise it becomes a channel for user enumeration or SMTP-status probing.
                _logger.LogError(ex, "Failed to send password reset email to {Email}", toEmail);
            }
        }

        // Cryptographically-random 6-digit numeric code. Kept numeric because that's what the
        // OtpInput component on the frontend expects and it's easier to type from an email.
        private static string GenerateNumericCode(int length)
        {
            Span<byte> buffer = stackalloc byte[length];
            RandomNumberGenerator.Fill(buffer);
            var chars = new char[length];
            for (int i = 0; i < length; i++)
            {
                chars[i] = (char)('0' + (buffer[i] % 10));
            }
            return new string(chars);
        }

        private static string HashToken(string token)
        {
            using var sha256 = SHA256.Create();
            byte[] hashedBytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(token));
            return Convert.ToBase64String(hashedBytes);
        }
    }
}
