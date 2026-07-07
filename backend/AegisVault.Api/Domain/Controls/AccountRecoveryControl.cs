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
    // InvalidCode covers every unverifiable case so the response stays generic;
    // PasswordReused only comes back after the code was proven valid
    public enum PasswordResetOutcome
    {
        Success,
        InvalidCode,
        PasswordReused,
    }

    public class AccountRecoveryControl
    {
        // NFSR-6.2: codes must expire within 10 min, we use 5. single-use enforced via ConsumedAt
        private static readonly TimeSpan RecoveryCodeLifetime = TimeSpan.FromMinutes(5);

        // NFSR-6.1: max 3 self-service resets per hour per email. admin-forced resets skip this
        private const int MaxSelfServiceResetsPerWindow = 3;
        private static readonly TimeSpan ResetRateLimitWindow = TimeSpan.FromHours(1);

        // separate cap on how many times a code can be tried at verify-reset-code / reset-password.
        // someone with a real code finishes in a try or two; this stops anyone grinding the 8-digit
        // OTP. kept on its own scope key so it doesn't share a bucket with the initiation limit above.
        private const int MaxVerifyAttemptsPerWindow = 10;
        private static readonly TimeSpan VerifyRateLimitWindow = TimeSpan.FromMinutes(15);

        private readonly iAccountRecoveryMapper _recoveryMapper;
        private readonly iUserAccountMapper _userAccountMapper;
        private readonly iUserCredentialMapper _credentialMapper;
        private readonly iSessionMapper _sessionMapper;
        private readonly iRateLimitCountersMapper _rateLimitMapper;
        private readonly iNotificationEmailClient _emailClient;
        private readonly AuditLogControl? _auditLogControl;

        public AccountRecoveryControl(
            iAccountRecoveryMapper recoveryMapper,
            iUserAccountMapper userAccountMapper,
            iUserCredentialMapper credentialMapper,
            iSessionMapper sessionMapper,
            iRateLimitCountersMapper rateLimitMapper,
            iNotificationEmailClient emailClient,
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

        // 1. Initiate a password reset. Returns false only when rate limited; unknown accounts
        // still return true so we don't reveal whether the account exists.
        public async Task<bool> InitiatePasswordResetAsync(string email, bool isAdminInitiated = false)
        {
            if (!isAdminInitiated)
            {
                // bump and read the counter in one atomic statement (NFSR-6.1). the old read-then-write
                // let two requests fired at the same time both see the old count and slide past the
                // 3/hour cap; this is the same increment the login path already uses. counted against
                // the raw email either way so the limit itself doesn't give away whether the account exists.
                var count = await _rateLimitMapper.IncrementAndGetAsync(
                    email.Trim().ToLowerInvariant(),
                    ScopeType.EMAIL,
                    ActionType.ACCOUNT_RECOVERY,
                    (int)ResetRateLimitWindow.TotalMinutes);
                if (count > MaxSelfServiceResetsPerWindow)
                {
                    return false;
                }
            }

            var user = await _userAccountMapper.FindByUsernameAsync(email);
            if (user == null) return true;

            string rawCode = GenerateNumericCode(8); // NFSR-4.1: email OTP is at least 8 chars
            // bcrypt, not a bare SHA-256: a leaked DB alone can't brute-force an 8-digit code offline,
            // and there's no reversible lookup by hash (we BCrypt.Verify, same as backup codes)
            string codeHash = BCrypt.Net.BCrypt.HashPassword(rawCode, AuthenticationControl.BcryptWorkFactor);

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

        // Counts a verify/reset attempt and says whether the caller has run out of tries for the
        // window. Called before we check the code so brute-forcing the OTP gets cut off (NFSR-2.1).
        public async Task<bool> IsRecoveryVerificationThrottledAsync(string email)
        {
            var count = await _rateLimitMapper.IncrementAndGetAsync(
                $"verify:{email.Trim().ToLowerInvariant()}",
                ScopeType.EMAIL,
                ActionType.ACCOUNT_RECOVERY,
                (int)VerifyRateLimitWindow.TotalMinutes);
            return count > MaxVerifyAttemptsPerWindow;
        }

        // 2. Verify a reset code belongs to the given email and is still valid. Does not consume.
        public async Task<bool> VerifyResetCodeAsync(string email, string code)
        {
            var user = await _userAccountMapper.FindByUsernameAsync(email);
            if (user == null || string.IsNullOrWhiteSpace(code)) return false;

            // OTPs are bcrypt now, so pull the user's active codes and verify each (the query already
            // drops expired and consumed ones)
            var active = await _recoveryMapper.FindActiveEmailOtpCodesAsync(user.UserId);
            return active.Any(c => BCrypt.Net.BCrypt.Verify(code, c.CodeHash));
        }

        // 3. Reset the password directly without the old password.
        public async Task<PasswordResetOutcome> ResetPasswordAsync(string email, string code, string newPassword)
        {
            var user = await _userAccountMapper.FindByUsernameAsync(email);
            if (user == null || string.IsNullOrWhiteSpace(code)) return PasswordResetOutcome.InvalidCode;

            var active = await _recoveryMapper.FindActiveEmailOtpCodesAsync(user.UserId);
            var matched = active.FirstOrDefault(c => BCrypt.Net.BCrypt.Verify(code, c.CodeHash));
            if (matched is null) return PasswordResetOutcome.InvalidCode;

            // reuse check runs AFTER code validation, otherwise this becomes a password oracle.
            // code isn't consumed on this rejection so the user can retry with a different password
            if (await IsCurrentPasswordAsync(user.UserId, newPassword))
            {
                return PasswordResetOutcome.PasswordReused;
            }

            // consume atomically; if a concurrent request already spent it, treat this as invalid
            if (!await _recoveryMapper.TryConsumeRecoveryCodeAsync(matched.RecoveryCodeId))
            {
                return PasswordResetOutcome.InvalidCode;
            }

            string newPasswordHash = BCrypt.Net.BCrypt.HashPassword(newPassword, AuthenticationControl.BcryptWorkFactor);
            await _credentialMapper.UpdatePasswordHashAsync(user.UserId, newPasswordHash);
            // SFR-1.12: kill all sessions so anyone already inside gets kicked out
            await _sessionMapper.RevokeAllForUserAsync(user.UserId);
            await AuditPasswordResetSuccessAsync(user.UserId, user.Role.ToString(), "EMAIL_OTP");
            return PasswordResetOutcome.Success;
        }

        // 4. Fresh backup codes; wipes the old set so only one is active. Plaintext comes back
        // once, DB only keeps bcrypt hashes (SFR-1.9: never shown again).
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
                    // work factor 11, same as password hashes
                    CodeHash = BCrypt.Net.BCrypt.HashPassword(raw, workFactor: AuthenticationControl.BcryptWorkFactor),
                    CreatedAt = now,
                    // backup codes only die on use, regeneration, or password reset
                    ExpiresAt = DateTimeOffset.MaxValue,
                    ConsumedAt = null,
                });
            }
            await _recoveryMapper.InsertRecoveryCodesAsync(rows);
            return codes;
        }

        // read-only lookup so callers can bcrypt-verify without consuming
        public Task<List<RecoveryCode>> PeekActiveBackupCodesAsync(Guid userId)
            => _recoveryMapper.FindActiveBackupCodesAsync(userId);

        // 5. SFR-1.16: consumes the code on success. the consume is a conditional update, so if two
        // requests race on the same code only one of them wins and the code is never spent twice.
        public async Task<bool> VerifyAndConsumeBackupCodeAsync(Guid userId, string code)
        {
            if (string.IsNullOrWhiteSpace(code)) return false;
            var active = await _recoveryMapper.FindActiveBackupCodesAsync(userId);
            foreach (var candidate in active)
            {
                if (BCrypt.Net.BCrypt.Verify(code, candidate.CodeHash))
                {
                    return await _recoveryMapper.TryConsumeRecoveryCodeAsync(candidate.RecoveryCodeId);
                }
            }
            return false;
        }

        // 6. Same as #3 but with a backup code instead of an emailed OTP. Matched without
        // consuming first so a password-reuse rejection doesn't burn the code.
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

            // consume atomically before touching the password; a lost race means someone else already used it
            if (!await _recoveryMapper.TryConsumeRecoveryCodeAsync(matched.RecoveryCodeId))
            {
                return PasswordResetOutcome.InvalidCode;
            }

            string newPasswordHash = BCrypt.Net.BCrypt.HashPassword(newPassword, AuthenticationControl.BcryptWorkFactor);
            await _credentialMapper.UpdatePasswordHashAsync(user.UserId, newPasswordHash);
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

        private async Task<bool> IsCurrentPasswordAsync(Guid userId, string candidatePassword)
        {
            var credentials = await _credentialMapper.FindCredentialByUserIdAsync(userId);
            return credentials is not null
                && !string.IsNullOrEmpty(credentials.PasswordHash)
                && BCrypt.Net.BCrypt.Verify(candidatePassword, credentials.PasswordHash);
        }

        // NFSR-1.4: 14 chars from a 32-symbol alphabet = 70 bits entropy (>=64 required).
        // Alphabet excludes ambiguous 0/O/I/1 and is a power of two so byte%32 has no modulo bias.
        private const string BackupCodeAlphabet = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ";
        private const int BackupCodeLength = 14;
        private static string GenerateBackupCodeString()
        {
            Span<byte> buffer = stackalloc byte[BackupCodeLength];
            RandomNumberGenerator.Fill(buffer);
            var chars = new char[BackupCodeLength];
            for (int i = 0; i < BackupCodeLength; i++)
            {
                chars[i] = BackupCodeAlphabet[buffer[i] % BackupCodeAlphabet.Length];
            }
            return new string(chars);
        }

        // crypto-random digits, numeric because that's what the frontend OtpInput expects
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
    }
}