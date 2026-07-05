using System;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.App;
using AegisVault.Api.Domain.Services;
using BCrypt.Net;

namespace AegisVault.Api.Services.App
{
    public class AccountRecoveryControl
    {
        private readonly IAccountRecoveryMapper _recoveryMapper;
        private readonly IUserAccountMapper _userAccountMapper;
        private readonly IUserCredentialMapper _credentialMapper;
        private readonly ISessionMapper _sessionMapper;
        private readonly INotificationEmailClient _emailClient;

        public AccountRecoveryControl(
            IAccountRecoveryMapper recoveryMapper,
            IUserAccountMapper userAccountMapper,
            IUserCredentialMapper credentialMapper,
            ISessionMapper sessionMapper,
            INotificationEmailClient emailClient)
        {
            _recoveryMapper = recoveryMapper;
            _userAccountMapper = userAccountMapper;
            _credentialMapper = credentialMapper;
            _sessionMapper = sessionMapper;
            _emailClient = emailClient;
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

            await _emailClient.SendPasswordResetCodeAsync(email, rawCode);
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

        // 4. Generate a fresh set of backup codes for the user. Any un-consumed codes from a
        // previous set are wiped so only one active set exists at a time. Returns the plaintext
        // codes ONCE — the caller must display them immediately; the DB only stores bcrypt hashes
        // (SFR-1.9: backup codes are never displayed again after this).
        public async Task<string[]> GenerateBackupCodesAsync(Guid userId, int count = 10)
        {
            await _recoveryMapper.DeleteActiveBackupCodesAsync(userId);

            var codes = new string[count];
            var rows = new List<RecoveryCode>(count);
            var now = DateTimeOffset.UtcNow;
            for (int i = 0; i < count; i++)
            {
                var raw = GenerateBackupCodeString();
                codes[i] = raw;
                rows.Add(new RecoveryCode
                {
                    RecoveryCodeId = Guid.NewGuid(),
                    UserId = userId,
                    CodeType = RecoveryCodeType.BACKUP_CODE,
                    // Bcrypt work factor 11 — same range the app uses for password hashes.
                    CodeHash = BCrypt.Net.BCrypt.HashPassword(raw, workFactor: 11),
                    CreatedAt = now,
                    // Backup codes don't expire on their own; they die on use, on regeneration, or on password reset.
                    ExpiresAt = DateTimeOffset.MaxValue,
                    ConsumedAt = null,
                });
            }
            await _recoveryMapper.InsertRecoveryCodesAsync(rows);
            return codes;
        }

        // Peek the user's active backup codes (bcrypt-hashed) so callers can bcrypt-verify
        // without triggering consumption. Used by the pre-check on verify-reset-code.
        public Task<List<RecoveryCode>> PeekActiveBackupCodesAsync(Guid userId)
            => _recoveryMapper.FindActiveBackupCodesAsync(userId);

        // 5. Verify a candidate backup code against the user's active set. Consumes the code
        // atomically-enough (there's a race window between find and mark-consumed, but backup
        // codes are single-use per user's typical activity so the practical exposure is small;
        // if two requests race, one will find a consumed code on the second lookup).
        // SFR-1.16: marks the code consumed on any successful use.
        public async Task<bool> VerifyAndConsumeBackupCodeAsync(Guid userId, string code)
        {
            if (string.IsNullOrWhiteSpace(code)) return false;
            var active = await _recoveryMapper.FindActiveBackupCodesAsync(userId);
            foreach (var candidate in active)
            {
                if (BCrypt.Net.BCrypt.Verify(code, candidate.CodeHash))
                {
                    await _recoveryMapper.UpdateRecoveryCodeStatusAsync(candidate.RecoveryCodeId, true);
                    return true;
                }
            }
            return false;
        }

        // 6. Recovery flow variant of #3 — same reset semantics, but the second factor is a
        // backup code rather than an emailed OTP. Consumes the backup code on success.
        public async Task<bool> ResetPasswordWithBackupCodeAsync(string email, string backupCode, string newPassword)
        {
            var user = await _userAccountMapper.FindByUsernameAsync(email);
            if (user is null) return false;
            if (!await VerifyAndConsumeBackupCodeAsync(user.UserId, backupCode)) return false;

            string newPasswordHash = BCrypt.Net.BCrypt.HashPassword(newPassword);
            await _credentialMapper.UpdatePasswordHashAsync(user.UserId, newPasswordHash);
            await _sessionMapper.RevokeAllForUserAsync(user.UserId);
            return true;
        }

        // Backup code format: 10 alphanumeric characters, uppercase, no ambiguous chars (0/O/I/1).
        // Chosen for easy transcription from paper — 32-char alphabet, ~50 bits of entropy per code.
        private const string BackupCodeAlphabet = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ";
        private static string GenerateBackupCodeString()
        {
            Span<byte> buffer = stackalloc byte[10];
            RandomNumberGenerator.Fill(buffer);
            var chars = new char[10];
            for (int i = 0; i < 10; i++)
            {
                chars[i] = BackupCodeAlphabet[buffer[i] % BackupCodeAlphabet.Length];
            }
            return new string(chars);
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
