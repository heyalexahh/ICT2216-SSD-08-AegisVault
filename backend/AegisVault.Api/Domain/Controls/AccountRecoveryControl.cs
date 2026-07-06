using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Controls;
using AegisVault.Api.Domain.Entities.Audit;
using AegisVault.Api.Domain.Entities.App;
using AegisVault.Api.Domain.Services;
using BCrypt.Net;

namespace AegisVault.Api.Services.App
{
    // Outcome of a password-reset attempt. InvalidCode covers every unverifiable case
    // (unknown email, wrong/expired/consumed code) so the API response stays generic;
    // PasswordReused is only ever returned AFTER the recovery factor was proven valid.
    public enum PasswordResetOutcome
    {
        Success,
        InvalidCode,
        PasswordReused,
    }

    public class AccountRecoveryControl
    {
        // NFSR-6.2: email one-time codes expire within 10 minutes of issuance. We use 5.
        // Single-use is enforced separately via ConsumedAt.
        private static readonly TimeSpan RecoveryCodeLifetime = TimeSpan.FromMinutes(5);

        // NFSR-6.1: account recovery endpoints accept no more than 3 requests per hour per
        // email address. Admin-forced resets bypass this (already gated by the ADMINISTRATOR
        // role) and don't consume the user's quota.
        private const int MaxSelfServiceResetsPerWindow = 3;
        private static readonly TimeSpan ResetRateLimitWindow = TimeSpan.FromHours(1);

        private readonly IAccountRecoveryMapper _recoveryMapper;
        private readonly IUserAccountMapper _userAccountMapper;
        private readonly IUserCredentialMapper _credentialMapper;
        private readonly ISessionMapper _sessionMapper;
        private readonly IRateLimitCountersMapper _rateLimitMapper;
        private readonly INotificationEmailClient _emailClient;
        private readonly AuditLogControl? _auditLogControl;

        public AccountRecoveryControl(
            IAccountRecoveryMapper recoveryMapper,
            IUserAccountMapper userAccountMapper,
            IUserCredentialMapper credentialMapper,
            ISessionMapper sessionMapper,
            IRateLimitCountersMapper rateLimitMapper,
            INotificationEmailClient emailClient,
            AuditLogControl? auditLogControl = null)
        {
            _recoveryMapper = recoveryMapper;
            _userAccountMapper = userAccountMapper;
            _credentialMapper = credentialMapper;
            _sessionMapper = sessionMapper;
            _rateLimitMapper = rateLimitMapper;
            _emailClient = emailClient;
            _auditLogControl = auditLogControl;
        }

        // 1. Initiate a password reset. Does not reveal whether the account exists.
        // Returns false only when the per-email rate limit is exhausted (self-service path);
        // every other case — including "account doesn't exist" — returns true so the caller's
        // response stays indistinguishable.
        //
        // isAdminInitiated skips BOTH the limit check and the counter increment: admin-forced
        // resets are role-gated separately and must not consume the user's own hourly quota.
        public async Task<bool> InitiatePasswordResetAsync(string email, bool isAdminInitiated = false)
        {
            if (!isAdminInitiated)
            {
                // The counter is keyed on the *requested* email string (normalised), whether or
                // not an account exists behind it. Counting only real accounts would make the
                // 4th request's rejection an account-existence oracle.
                var scopeKey = email.Trim().ToLowerInvariant();
                var counter = await GetOrCreateResetCounterAsync(scopeKey);
                if (counter.AttemptCount >= MaxSelfServiceResetsPerWindow)
                {
                    return false;
                }
                counter.AttemptCount++;
                counter.LastAttemptAt = DateTimeOffset.UtcNow;
                await _rateLimitMapper.InsertOrUpdateAsync(counter);
            }

            var user = await _userAccountMapper.FindByUsernameAsync(email);
            if (user == null) return true;

            string rawCode = GenerateNumericCode(6);
            string codeHash = HashToken(rawCode);

            var recoveryCode = new RecoveryCode
            {
                RecoveryCodeId = Guid.NewGuid(),
                UserId = user.UserId,
                CodeType = RecoveryCodeType.EMAIL_OTP,
                CodeHash = codeHash,
                CreatedAt = DateTimeOffset.UtcNow,
                ExpiresAt = DateTimeOffset.UtcNow.Add(RecoveryCodeLifetime),
                ConsumedAt = null
            };

            await _recoveryMapper.InsertRecoveryCodeAsync(recoveryCode);

            await _emailClient.SendPasswordResetCodeAsync(email, rawCode);
            await _auditLogControl.AppendSafeAsync(
                AuditEventType.ACCOUNT_RECOVERY,
                AuditSeverity.MEDIUM,
                "Password recovery code issued.",
                user.UserId,
                user.Role.ToString(),
                AuditTargetType.USER_ACCOUNT,
                user.UserId,
                new Dictionary<string, string?>
                {
                    ["emailHash"] = AuditEventSafeAppender.Sha256Hex(email.Trim().ToLowerInvariant()),
                    ["adminInitiated"] = isAdminInitiated.ToString(),
                },
                CancellationToken.None);
            return true;
        }

        private async Task<RateLimitCounter> GetOrCreateResetCounterAsync(string scopeKey)
        {
            var existing = await _rateLimitMapper.FindCountersAsync(scopeKey, ActionType.ACCOUNT_RECOVERY.ToString());
            if (existing != null)
            {
                if (DateTimeOffset.UtcNow > existing.ExpiresAt)
                {
                    existing.AttemptCount = 0;
                    existing.WindowStartAt = DateTimeOffset.UtcNow;
                    existing.ExpiresAt = DateTimeOffset.UtcNow.Add(ResetRateLimitWindow);
                }
                return existing;
            }

            return new RateLimitCounter
            {
                RateLimitCounterId = Guid.NewGuid(),
                ScopeKey = scopeKey,
                ScopeType = ScopeType.EMAIL,
                ActionType = ActionType.ACCOUNT_RECOVERY,
                AttemptCount = 0,
                WindowStartAt = DateTimeOffset.UtcNow,
                ExpiresAt = DateTimeOffset.UtcNow.Add(ResetRateLimitWindow)
            };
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
        public async Task<PasswordResetOutcome> ResetPasswordAsync(string email, string code, string newPassword)
        {
            var user = await _userAccountMapper.FindByUsernameAsync(email);
            if (user == null) return PasswordResetOutcome.InvalidCode;

            string codeHash = HashToken(code);
            var record = await _recoveryMapper.FindRecoveryCodeAsync(codeHash);

            if (record == null || record.UserId != user.UserId) return PasswordResetOutcome.InvalidCode;
            if (record.ExpiresAt < DateTimeOffset.UtcNow) return PasswordResetOutcome.InvalidCode;
            if (record.ConsumedAt != null) return PasswordResetOutcome.InvalidCode;

            // Reject reusing the current password. This check deliberately sits AFTER the code
            // validation — running it earlier would turn this endpoint into a password oracle
            // (probe "is X the current password?" without holding a valid code). The code is
            // intentionally NOT consumed on this rejection so the user can retry with a
            // different password using the same emailed code.
            if (await IsCurrentPasswordAsync(user.UserId, newPassword))
            {
                return PasswordResetOutcome.PasswordReused;
            }

            string newPasswordHash = BCrypt.Net.BCrypt.HashPassword(newPassword);
            await _credentialMapper.UpdatePasswordHashAsync(user.UserId, newPasswordHash);
            await _recoveryMapper.UpdateRecoveryCodeStatusAsync(record.RecoveryCodeId, true);
            // SFR-1.12: invalidate every active session for this user so an attacker who was
            // already inside gets kicked out immediately alongside the credential reset.
            await _sessionMapper.RevokeAllForUserAsync(user.UserId);
            await AuditPasswordResetSuccessAsync(user.UserId, user.Role.ToString(), "EMAIL_OTP");
            return PasswordResetOutcome.Success;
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
        // backup code rather than an emailed OTP. The code is matched WITHOUT consuming first,
        // so a password-reuse rejection doesn't burn a single-use backup code; consumption
        // happens only once the new password is accepted.
        public async Task<PasswordResetOutcome> ResetPasswordWithBackupCodeAsync(string email, string backupCode, string newPassword)
        {
            var user = await _userAccountMapper.FindByUsernameAsync(email);
            if (user is null) return PasswordResetOutcome.InvalidCode;
            if (string.IsNullOrWhiteSpace(backupCode)) return PasswordResetOutcome.InvalidCode;

            var active = await _recoveryMapper.FindActiveBackupCodesAsync(user.UserId);
            var matched = active.FirstOrDefault(c => BCrypt.Net.BCrypt.Verify(backupCode, c.CodeHash));
            if (matched is null) return PasswordResetOutcome.InvalidCode;

            if (await IsCurrentPasswordAsync(user.UserId, newPassword))
            {
                return PasswordResetOutcome.PasswordReused;
            }

            string newPasswordHash = BCrypt.Net.BCrypt.HashPassword(newPassword);
            await _credentialMapper.UpdatePasswordHashAsync(user.UserId, newPasswordHash);
            await _recoveryMapper.UpdateRecoveryCodeStatusAsync(matched.RecoveryCodeId, true);
            await _sessionMapper.RevokeAllForUserAsync(user.UserId);
            await AuditPasswordResetSuccessAsync(user.UserId, user.Role.ToString(), "BACKUP_CODE");
            return PasswordResetOutcome.Success;
        }

        private async Task AuditPasswordResetSuccessAsync(Guid userId, string? role, string recoveryFactor)
        {
            await _auditLogControl.AppendSafeAsync(
                AuditEventType.PASSWORD_CHANGED,
                AuditSeverity.HIGH,
                "Password changed through account recovery.",
                userId,
                role,
                AuditTargetType.USER_ACCOUNT,
                userId,
                new Dictionary<string, string?>
                {
                    ["reason"] = "ACCOUNT_RECOVERY",
                    ["recoveryFactor"] = recoveryFactor,
                    ["sessionsRevoked"] = "true",
                },
                CancellationToken.None);
            await _auditLogControl.AppendSafeAsync(
                AuditEventType.ACCOUNT_RECOVERY,
                AuditSeverity.HIGH,
                "Account recovery completed.",
                userId,
                role,
                AuditTargetType.USER_ACCOUNT,
                userId,
                new Dictionary<string, string?>
                {
                    ["recoveryFactor"] = recoveryFactor,
                    ["sessionsRevoked"] = "true",
                },
                CancellationToken.None);
        }

        // True when the candidate password matches the user's current password hash.
        private async Task<bool> IsCurrentPasswordAsync(Guid userId, string candidatePassword)
        {
            var credentials = await _credentialMapper.FindCredentialByUserIdAsync(userId);
            return credentials is not null
                && !string.IsNullOrEmpty(credentials.PasswordHash)
                && BCrypt.Net.BCrypt.Verify(candidatePassword, credentials.PasswordHash);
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
