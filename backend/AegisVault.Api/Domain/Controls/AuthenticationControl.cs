using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Controls;
using AegisVault.Api.Domain.Entities.Audit;
using AegisVault.Api.Domain.Entities.App;
using BCrypt.Net;
using OtpNet;
using Microsoft.AspNetCore.DataProtection;

namespace AegisVault.Api.Services.App
{
    // 1. Define the Login Result record
    public record LoginResult(bool IsAuthenticated, string? ErrorMessage, Guid? UserId = null);

    // 2. Define the Authentication Control
    public class AuthenticationControl
    {
        private readonly IUserAccountMapper _userAccountMapper;
        private readonly IUserCredentialMapper _credentialMapper;
        private readonly IRateLimitCountersMapper _rateLimitMapper;
        private readonly IDataProtector _totpProtector;
        private readonly AuditLogControl? _auditLogControl;

        public AuthenticationControl(
            IUserAccountMapper userAccountMapper,
            IUserCredentialMapper credentialMapper,
            IRateLimitCountersMapper rateLimitMapper,
            IDataProtectionProvider dataProtectionProvider,
            AuditLogControl? auditLogControl = null)
        {
            _userAccountMapper = userAccountMapper;
            _credentialMapper = credentialMapper;
            _rateLimitMapper = rateLimitMapper;
            _totpProtector = dataProtectionProvider.CreateProtector("AegisVault.TotpSecret");
            _auditLogControl = auditLogControl;
        }

        public async Task<LoginResult> AuthenticateAsync(string email, string password, string clientIpAddress)
        {
            var user = await _userAccountMapper.FindByUsernameAsync(email);
            if (user == null)
            {
                await TryAuditAsync(AuditEventType.LOGIN_FAILURE, AuditSeverity.MEDIUM, "Password login failed for unknown account.", Guid.Empty, null, AuditTargetType.USER_ACCOUNT, null, clientIpAddress, null, new Dictionary<string, string?>
                {
                    ["emailHash"] = Sha256Hex(email.Trim().ToLowerInvariant()),
                    ["reason"] = "UNKNOWN_USER",
                });
                return new LoginResult(false, "Invalid email or password.");
            }

            // 1. Rate Limit Check (IP and Email)
            var ipRateLimit = await GetOrCreateRateLimitAsync(clientIpAddress, ActionType.LOGIN);
            var userRateLimit = await GetOrCreateRateLimitAsync(email, ActionType.LOGIN);

            if (ipRateLimit.AttemptCount >= 5 || userRateLimit.AttemptCount >= 5)
            {
                await TryAuditAsync(AuditEventType.LOGIN_FAILURE, AuditSeverity.HIGH, "Password login blocked by rate limit.", user.UserId, user.Role.ToString(), AuditTargetType.USER_ACCOUNT, user.UserId, clientIpAddress, null, new Dictionary<string, string?>
                {
                    ["reason"] = "RATE_LIMIT",
                });
                return new LoginResult(false, "Too many login attempts. Please try again later.");
            }

            // 2. Fetch Credentials
            var credentials = await _credentialMapper.FindCredentialByUserIdAsync(user.UserId);
            if (credentials == null)
            {
                await TryAuditAsync(AuditEventType.LOGIN_FAILURE, AuditSeverity.HIGH, "Password login failed because credentials were unavailable.", user.UserId, user.Role.ToString(), AuditTargetType.USER_ACCOUNT, user.UserId, clientIpAddress, null, new Dictionary<string, string?>
                {
                    ["reason"] = "MISSING_CREDENTIALS",
                });
                return new LoginResult(false, "Invalid email or password.");
            }

            // 3. Check Account Lock
            if (credentials.LockedUntil.HasValue && credentials.LockedUntil.Value > DateTimeOffset.UtcNow)
            {
                var lockoutTimeRemaining = credentials.LockedUntil.Value - DateTimeOffset.UtcNow;
                await TryAuditAsync(AuditEventType.LOGIN_FAILURE, AuditSeverity.HIGH, "Password login failed because account is locked.", user.UserId, user.Role.ToString(), AuditTargetType.USER_ACCOUNT, user.UserId, clientIpAddress, null, new Dictionary<string, string?>
                {
                    ["reason"] = "ACCOUNT_LOCKED",
                    ["lockedUntil"] = credentials.LockedUntil.Value.ToUniversalTime().ToString("O"),
                });
                return new LoginResult(false, $"Account is locked. Try again in {lockoutTimeRemaining.TotalMinutes:F0} minutes.");
            }

            // 4. Verify Password using BCrypt
            bool isPasswordValid = BCrypt.Net.BCrypt.Verify(password, credentials.PasswordHash);

            if (!isPasswordValid)
            {
                // Handle failed attempt
                int newFailedCount = credentials.FailedLoginCount + 1;
                await _credentialMapper.UpdateFailedLoginCountAsync(user.UserId, newFailedCount);

                ipRateLimit.AttemptCount++;
                userRateLimit.AttemptCount++;
                await _rateLimitMapper.InsertOrUpdateAsync(ipRateLimit);
                await _rateLimitMapper.InsertOrUpdateAsync(userRateLimit);

                if (newFailedCount >= 5)
                {
                    var lockUntil = DateTimeOffset.UtcNow.AddMinutes(15);
                    await _credentialMapper.UpdateLockedUntilAsync(user.UserId, lockUntil);
                    await TryAuditAsync(AuditEventType.ACCOUNT_LOCKOUT, AuditSeverity.CRITICAL, "Account locked after repeated failed password attempts.", user.UserId, user.Role.ToString(), AuditTargetType.USER_ACCOUNT, user.UserId, clientIpAddress, null, new Dictionary<string, string?>
                    {
                        ["failedLoginCount"] = newFailedCount.ToString(),
                        ["lockedUntil"] = lockUntil.ToUniversalTime().ToString("O"),
                    });
                    return new LoginResult(false, "Too many failed attempts. Account locked for 15 minutes.");
                }

                await TryAuditAsync(AuditEventType.LOGIN_FAILURE, AuditSeverity.MEDIUM, "Password login failed.", user.UserId, user.Role.ToString(), AuditTargetType.USER_ACCOUNT, user.UserId, clientIpAddress, null, new Dictionary<string, string?>
                {
                    ["reason"] = "BAD_PASSWORD",
                    ["failedLoginCount"] = newFailedCount.ToString(),
                });
                return new LoginResult(false, "Invalid email or password.");
            }

            // 5. Reject disabled or admin-locked accounts with the generic error so account status is never disclosed (FR-6.2, SFR-1.6, SFR-1.16). Checked after password verification so this path is indistinguishable from a wrong password.
            if (user.AccountStatus == AccountStatus.DISABLED || user.AccountStatus == AccountStatus.LOCKED)
            {
                await TryAuditAsync(AuditEventType.LOGIN_FAILURE, AuditSeverity.HIGH, "Password login failed because account is not active.", user.UserId, user.Role.ToString(), AuditTargetType.USER_ACCOUNT, user.UserId, clientIpAddress, null, new Dictionary<string, string?>
                {
                    ["reason"] = user.AccountStatus.ToString(),
                });
                return new LoginResult(false, "Invalid email or password.");
            }

            // 6. Successful Login — reset lockout state and any existing rate-limit counters.
            // ResetCounterAsync is a no-op if the counter row doesn't exist yet (first successful
            // login has nothing to reset), so we don't need to persist fresh zero-count rows here.
            await _credentialMapper.UpdateFailedLoginCountAsync(user.UserId, 0);
            await _credentialMapper.UpdateLockedUntilAsync(user.UserId, null);
            await _rateLimitMapper.ResetCounterAsync(ipRateLimit.RateLimitCounterId);
            await _rateLimitMapper.ResetCounterAsync(userRateLimit.RateLimitCounterId);

            return new LoginResult(true, "Authentication successful.", user.UserId);
        }

        public async Task<bool> VerifyTotpAsync(Guid userId, string totpCode)
        {
            var credentials = await _credentialMapper.FindCredentialByUserIdAsync(userId);
            if (credentials == null || string.IsNullOrEmpty(credentials.TotpSecretEncrypted))
            {
                return false;
            }

            try
            {
                string decryptedSecretBase32 = _totpProtector.Unprotect(credentials.TotpSecretEncrypted);
                byte[] secretKeyBytes = Base32Encoding.ToBytes(decryptedSecretBase32);

                var totp = new Totp(secretKeyBytes);
                // ±1 30s step tolerance — absorbs boundary races and small clock drift between
                // the container host and the user's device. Otp.NET defaults to zero, which is
                // too strict for real-world use.
                bool ok = totp.VerifyTotp(totpCode, out _, new VerificationWindow(previous: 1, future: 1));
                if (!ok) return false;

                // First successful verification completes setup: flip TotpEnabled AND move the
                // account from PENDING_VERIFICATION to ACTIVE (SFR-1.4).
                if (!credentials.TotpEnabled)
                {
                    await _credentialMapper.SetTotpEnabledAsync(userId, true);
                    var user = await _userAccountMapper.FindByIdAsync(userId);
                    if (user is not null && user.AccountStatus == AccountStatus.PENDING_VERIFICATION)
                    {
                        user.AccountStatus = AccountStatus.ACTIVE;
                        user.UpdatedAt = DateTimeOffset.UtcNow;
                        await _userAccountMapper.UpdateAsync(user);
                    }
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        // Idempotent: if setup is in progress (secret stored, TotpEnabled=false), replay the same
        // secret so page refreshes don't invalidate the authenticator. Refuse if already enabled —
        // resetting TOTP is a separate, security-sensitive operation.
        public async Task<string> EnableTotpAsync(Guid userId)
        {
            var credentials = await _credentialMapper.FindCredentialByUserIdAsync(userId);
            if (credentials == null) throw new InvalidOperationException("User credentials not found.");

            if (credentials.TotpEnabled)
            {
                throw new InvalidOperationException("Two-factor authentication is already enabled.");
            }

            if (!string.IsNullOrEmpty(credentials.TotpSecretEncrypted))
            {
                return _totpProtector.Unprotect(credentials.TotpSecretEncrypted);
            }

            byte[] secretKeyBytes = KeyGeneration.GenerateRandomKey(20);
            string base32Secret = Base32Encoding.ToString(secretKeyBytes);
            string encryptedSecret = _totpProtector.Protect(base32Secret);

            await _credentialMapper.UpdateTotpSecretAsync(userId, encryptedSecret);

            return base32Secret;
        }

        public async Task<bool> ChangePasswordAsync(Guid userId, string oldPassword, string newPassword)
        {
            var credentials = await _credentialMapper.FindCredentialByUserIdAsync(userId);
            if (credentials == null) return false;

            bool isValidOld = BCrypt.Net.BCrypt.Verify(oldPassword, credentials.PasswordHash);
            if (!isValidOld) return false;

            string newHash = BCrypt.Net.BCrypt.HashPassword(newPassword);
            await _credentialMapper.UpdatePasswordHashAsync(userId, newHash);
            return true;
        }

        // Helper method to manage Rate Limit records
        private async Task<RateLimitCounter> GetOrCreateRateLimitAsync(string scopeKey, ActionType actionType)
        {
            var existing = await _rateLimitMapper.FindCountersAsync(scopeKey, actionType.ToString());
            
            if (existing != null)
            {
                // If the sliding window has expired, reset the counter
                if (DateTimeOffset.UtcNow > existing.ExpiresAt)
                {
                    existing.AttemptCount = 0;
                    existing.WindowStartAt = DateTimeOffset.UtcNow;
                    existing.ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(15); // 15 minute window
                }
                return existing;
            }

            return new RateLimitCounter
            {
                RateLimitCounterId = Guid.NewGuid(),
                ScopeKey = scopeKey,
                ActionType = actionType,
                ScopeType = ScopeType.IP, // You can refine this logic to differentiate IP vs Email
                AttemptCount = 0,
                WindowStartAt = DateTimeOffset.UtcNow,
                ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(15)
            };
        }

        private async Task TryAuditAsync(
            AuditEventType eventType,
            AuditSeverity severity,
            string summary,
            Guid actorId,
            string? actorRole,
            AuditTargetType? targetType,
            Guid? targetId,
            string? sourceIp,
            string? userAgent,
            IReadOnlyDictionary<string, string?> metadata)
        {
            if (_auditLogControl is null) return;
            try
            {
                await _auditLogControl.AppendAsync(new AuditEventRequest(
                    eventType,
                    severity,
                    summary,
                    new AuditActorContext(actorId, actorRole),
                    new AuditTargetContext(targetType, targetId),
                    new AuditMetadataContext(sourceIp, userAgent, null, metadata)),
                    CancellationToken.None);
            }
            catch
            {
                // Authentication must not fail-open or fail-closed because audit persistence is briefly unavailable.
            }
        }

        private static string Sha256Hex(string value)
        {
            var bytes = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(value));
            return Convert.ToHexString(bytes).ToLowerInvariant();
        }
    }
}
