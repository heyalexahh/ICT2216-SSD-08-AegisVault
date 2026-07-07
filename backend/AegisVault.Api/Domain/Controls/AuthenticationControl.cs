using System;
using System.Threading.Tasks;
using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Controls;
using AegisVault.Api.Domain.Entities.App;
using AegisVault.Api.Domain.Interfaces;
using AegisVault.Api.Domain.Services;
using BCrypt.Net;
using OtpNet;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using AuditEventType = AegisVault.Api.Domain.Entities.Audit.AuditEventType;
using AuditSeverity = AegisVault.Api.Domain.Entities.Audit.AuditSeverity;
using AuditTargetType = AegisVault.Api.Domain.Entities.Audit.AuditTargetType;

namespace AegisVault.Api.Services.App
{
    public record LoginResult(bool IsAuthenticated, string? ErrorMessage, Guid? UserId = null);

    public class AuthenticationControl
    {
        // NFSR-1.2: bcrypt work factor for passwords and backup codes
        public const int BcryptWorkFactor = 12;

        // hash we verify against when the account doesn't exist, so an unknown email takes the same
        // time as a wrong password and can't be picked out by timing (SFR-1.7)
        private static readonly string DummyPasswordHash =
            BCrypt.Net.BCrypt.HashPassword("aegisvault-nonexistent-account", BcryptWorkFactor);

        private readonly iUserAccountMapper _userAccountMapper;
        private readonly iUserCredentialMapper _credentialMapper;
        private readonly iRateLimitCountersMapper _rateLimitMapper;
        private readonly IDataProtector _totpProtector;
        private readonly iSecretProtector? _secretProtector;
        private readonly iSessionMapper? _sessionMapper;
        private readonly Domain.Controls.AuditLogControl? _auditLogControl;
        private readonly Domain.Controls.AdminAlertControl? _adminAlert;
        private readonly ILogger<AuthenticationControl> _logger;

        // NFSR-2.1/2.2: lockout and per-minute rate limits, all config-driven
        private readonly int _maxFailedAttempts;
        private readonly int _maxFailedTotpAttempts;
        private readonly int _lockoutWindowMinutes;
        private readonly int _lockoutMinutes;
        private readonly int _ipMaxPerMinute;
        private readonly int _accountMaxPerMinute;

        public AuthenticationControl(
            iUserAccountMapper userAccountMapper,
            iUserCredentialMapper credentialMapper,
            iRateLimitCountersMapper rateLimitMapper,
            IDataProtectionProvider dataProtectionProvider,
            IConfiguration? configuration = null,
            Domain.Controls.AuditLogControl? auditLogControl = null,
            iSecretProtector? secretProtector = null,
            iSessionMapper? sessionMapper = null,
            Domain.Controls.AdminAlertControl? adminAlert = null,
            ILogger<AuthenticationControl>? logger = null)
        {
            _userAccountMapper = userAccountMapper;
            _credentialMapper = credentialMapper;
            _rateLimitMapper = rateLimitMapper;
            _totpProtector = dataProtectionProvider.CreateProtector("AegisVault.TotpSecret");
            _secretProtector = secretProtector;
            _sessionMapper = sessionMapper;
            _auditLogControl = auditLogControl;
            _adminAlert = adminAlert;
            _logger = logger ?? NullLogger<AuthenticationControl>.Instance;
            _maxFailedAttempts = ReadInt(configuration, "Security:Lockout:MaxFailedAttempts", 5);
            _maxFailedTotpAttempts = ReadInt(configuration, "Security:Lockout:MaxTotpAttempts", 5);
            _lockoutWindowMinutes = ReadInt(configuration, "Security:Lockout:WindowMinutes", 15);
            _lockoutMinutes = ReadInt(configuration, "Security:Lockout:LockoutMinutes", 30);
            _ipMaxPerMinute = ReadInt(configuration, "Security:RateLimit:IpMaxPerMinute", 10);
            _accountMaxPerMinute = ReadInt(configuration, "Security:RateLimit:AccountMaxPerMinute", 5);
        }

        private static int ReadInt(IConfiguration? configuration, string key, int fallback)
        {
            return int.TryParse(configuration?[key], out var value) && value > 0 ? value : fallback;
        }

        // AES-256-GCM in production (iSecretProtector); tests without it fall back to Data Protection.
        private string ProtectTotpSecret(string base32) =>
            _secretProtector is not null ? _secretProtector.Protect(base32) : _totpProtector.Protect(base32);

        // try AES-GCM first, fall back to a legacy Data-Protection value from before the GCM switch
        private string UnprotectTotpSecret(string stored)
        {
            if (_secretProtector is not null)
            {
                try { return _secretProtector.Unprotect(stored); }
                catch (Exception ex)
                {
                    // this is usually just a pre-GCM Data-Protection value, but it could also be a
                    // genuine decrypt failure (e.g. a tampered ciphertext). log it so that case isn't
                    // completely silent, then let the legacy path have a go.
                    _logger.LogWarning(ex, "AES-GCM unprotect failed for a stored TOTP secret; trying the legacy Data-Protection path.");
                }
            }
            return _totpProtector.Unprotect(stored);
        }

        public async Task<LoginResult> AuthenticateAsync(string email, string password, string clientIpAddress)
        {
            // per-minute rate limits, 10/min per IP and 5/min per account (NFSR-2.2). checked before
            // we even look up the account so a real and a made-up email behave the same (SFR-1.6).
            var ipRateLimit = await GetOrCreateRateLimitAsync($"ip:{clientIpAddress}", ActionType.LOGIN, windowMinutes: 1);
            var userRateLimit = await GetOrCreateRateLimitAsync($"acct:{email}", ActionType.LOGIN, windowMinutes: 1);

            if (ipRateLimit.AttemptCount >= _ipMaxPerMinute || userRateLimit.AttemptCount >= _accountMaxPerMinute)
            {
                return new LoginResult(false, "Too many login attempts. Please try again later.");
            }

            var user = await _userAccountMapper.FindByUsernameAsync(email);
            var credentials = user is null ? null : await _credentialMapper.FindCredentialByUserIdAsync(user.UserId);
            var isLocked = credentials?.LockedUntil is { } lockedUntil && lockedUntil > DateTimeOffset.UtcNow;

            // always run exactly one bcrypt verify - against the dummy hash for an unknown account -
            // so timing doesn't give away whether the email exists (SFR-1.7)
            bool passwordMatches = BCrypt.Net.BCrypt.Verify(password, credentials?.PasswordHash ?? DummyPasswordHash);
            bool isPasswordValid = passwordMatches && user is not null && credentials is not null && !isLocked;

            if (!isPasswordValid)
            {
                // count every failure against the per-minute IP/account buckets, real account or not.
                // atomic upsert so a burst of parallel attempts can't overshoot the limit.
                await _rateLimitMapper.IncrementAndGetAsync($"ip:{clientIpAddress}", ScopeType.IP, ActionType.LOGIN, 1);
                await _rateLimitMapper.IncrementAndGetAsync($"acct:{email}", ScopeType.EMAIL, ActionType.LOGIN, 1);

                // FSR-6.6: correlate failures across ALL accounts to catch password spraying,
                // which per-account counters can't see. == not >=, so one alert per window.
                var globalFailures = await _rateLimitMapper.IncrementAndGetAsync(
                    "global:auth-failures", ScopeType.IP, ActionType.LOGIN, _lockoutWindowMinutes);
                if (globalFailures == 25 && _adminAlert is not null)
                {
                    await _adminAlert.RaiseAsync(
                        NotificationEventType.SECURITY_ALERT,
                        "Repeated authentication failures",
                        $"{globalFailures} failed logins across accounts within {_lockoutWindowMinutes} minutes.",
                        CancellationToken.None);
                }
                
                // the sliding lockout window + credential lock only make sense for a real, unlocked account
                if (user is not null && credentials is not null && !isLocked)
                {
                    // consecutive failures in a sliding window (NFSR-2.1); the window expiring resets the
                    // count, so old failures age out. we decide lockout on the count the increment gave
                    // back, so parallel requests can't slip past the ceiling.
                    var lockCount = await _rateLimitMapper.IncrementAndGetAsync($"lock:{email}", ScopeType.EMAIL, ActionType.LOGIN, _lockoutWindowMinutes);
                    await _credentialMapper.UpdateFailedLoginCountAsync(user.UserId, lockCount);

                    await AppendAuditAsync(
                        AuditEventType.LOGIN_FAILURE,
                        AuditSeverity.MEDIUM,
                        user.UserId,
                        $"Failed login attempt {lockCount} of {_maxFailedAttempts}.");

                    if (lockCount >= _maxFailedAttempts)
                    {
                        var lockUntil = DateTimeOffset.UtcNow.AddMinutes(_lockoutMinutes);
                        await _credentialMapper.UpdateLockedUntilAsync(user.UserId, lockUntil);
                        await AppendAuditAsync(
                            AuditEventType.ACCOUNT_LOCKOUT,
                            AuditSeverity.HIGH,
                            user.UserId,
                            $"Account locked for {_lockoutMinutes} minutes after {lockCount} consecutive failed logins.");
                        // FSR-6.6: repeated auth failures raise an admin alert
                        if (_adminAlert is not null)
                        {
                            await _adminAlert.RaiseAsync(
                                NotificationEventType.SECURITY_ALERT,
                                "Account lockout",
                                $"An account was locked after {lockCount} consecutive failed logins.",
                                CancellationToken.None);
                        }
                    }
                }

                return new LoginResult(false, "Invalid email or password.");
            }

            // same error as wrong password so we don't reveal the account is locked/disabled (FR-6.2, SFR-1.6, SFR-1.16)
            if (user!.AccountStatus == AccountStatus.DISABLED || user.AccountStatus == AccountStatus.LOCKED)
            {
                return new LoginResult(false, "Invalid email or password.");
            }

            // reset lockout + rate-limit counters. ResetCounterByScopeAsync is a no-op if the row doesn't exist yet
            await _credentialMapper.UpdateFailedLoginCountAsync(user.UserId, 0);
            await _credentialMapper.UpdateLockedUntilAsync(user.UserId, null);
            await _rateLimitMapper.ResetCounterByScopeAsync($"acct:{email}", ActionType.LOGIN);
            await _rateLimitMapper.ResetCounterByScopeAsync($"lock:{email}", ActionType.LOGIN);
            await AppendAuditAsync(
                AuditEventType.LOGIN_SUCCESS,
                AuditSeverity.LOW,
                user.UserId,
                "Password factor verified; pending TOTP.");

            return new LoginResult(true, "Authentication successful.", user.UserId);
        }

        private async Task AppendAuditAsync(AuditEventType eventType, AuditSeverity severity, Guid userId, string summary)
        {
            if (_auditLogControl is null) return;
            await _auditLogControl.AppendSafeAsync(
                eventType,
                severity,
                summary,
                userId,
                "USER",
                AuditTargetType.USER_ACCOUNT,
                userId,
                null,
                CancellationToken.None);
        }

        public async Task<bool> VerifyTotpAsync(Guid userId, string totpCode)
        {
            var credentials = await _credentialMapper.FindCredentialByUserIdAsync(userId);
            if (credentials == null || string.IsNullOrEmpty(credentials.TotpSecretEncrypted))
            {
                return false;
            }

            // the second factor gets the same brute-force protection as the password step (NFSR-2.1) -
            // otherwise someone who already has the password could hammer /verify-totp forever. the
            // lockout is shared with the password path through the credential row.
            if (credentials.LockedUntil is { } lockedUntil && lockedUntil > DateTimeOffset.UtcNow)
            {
                return false;
            }
            var totpWindow = await GetOrCreateRateLimitAsync($"totp:{userId}", ActionType.TOTP_VERIFY, windowMinutes: _lockoutWindowMinutes);
            if (totpWindow.AttemptCount >= _maxFailedTotpAttempts)
            {
                return false;
            }

            bool verified;
            long matchedStep = 0;
            try
            {
                string decryptedSecretBase32 = UnprotectTotpSecret(credentials.TotpSecretEncrypted);
                byte[] secretKeyBytes = Base32Encoding.ToBytes(decryptedSecretBase32);

                var totp = new Totp(secretKeyBytes);
                // allow one 30s step either side for clock drift, Otp.NET's default of zero is too strict
                verified = totp.VerifyTotp(totpCode, out matchedStep, new VerificationWindow(previous: 1, future: 1));
            }
            catch
            {
                verified = false;
            }

            if (!verified)
            {
                await RegisterFailedTotpAsync(userId);
                return false;
            }

            // a valid TOTP stays good for ~90s, so without this you could submit the same code twice.
            // remember the step we accepted and reject anything <= it, which makes each code single-use.
            // a replay isn't counted as a failed attempt, so a stray double-submit won't trip the lockout.
            if (credentials.TotpLastStep is { } lastStep && matchedStep <= lastStep)
            {
                return false;
            }
            await _credentialMapper.UpdateTotpLastStepAsync(userId, matchedStep);

            // success clears the failure counter so a later genuine typo starts from zero
            await _rateLimitMapper.ResetCounterByScopeAsync($"totp:{userId}", ActionType.TOTP_VERIFY);

            // first successful verify completes setup: TotpEnabled on, PENDING_VERIFICATION to ACTIVE (SFR-1.4)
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

        // same idea as the password lockout, for failed TOTP attempts (NFSR-2.1): count them in the
        // sliding window and lock the account once the ceiling's hit, with an admin alert.
        private async Task RegisterFailedTotpAsync(Guid userId)
        {
            // atomic increment so parallel TOTP guesses can't overshoot the ceiling
            var count = await _rateLimitMapper.IncrementAndGetAsync($"totp:{userId}", ScopeType.USER, ActionType.TOTP_VERIFY, _lockoutWindowMinutes);

            await AppendAuditAsync(
                AuditEventType.LOGIN_FAILURE,
                AuditSeverity.MEDIUM,
                userId,
                $"Failed TOTP verification attempt {count} of {_maxFailedTotpAttempts}.");

            if (count >= _maxFailedTotpAttempts)
            {
                var lockUntil = DateTimeOffset.UtcNow.AddMinutes(_lockoutMinutes);
                await _credentialMapper.UpdateLockedUntilAsync(userId, lockUntil);
                await AppendAuditAsync(
                    AuditEventType.ACCOUNT_LOCKOUT,
                    AuditSeverity.HIGH,
                    userId,
                    $"Account locked for {_lockoutMinutes} minutes after {count} consecutive failed TOTP attempts.");
                if (_adminAlert is not null)
                {
                    await _adminAlert.RaiseAsync(
                        NotificationEventType.SECURITY_ALERT,
                        "Account lockout",
                        $"An account was locked after {count} consecutive failed TOTP attempts.",
                        CancellationToken.None);
                }
            }
        }

        // idempotent during setup: replay the same secret so a page refresh doesn't invalidate
        // the authenticator. refuse if already enabled, resetting is a separate flow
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
                return UnprotectTotpSecret(credentials.TotpSecretEncrypted);
            }

            byte[] secretKeyBytes = KeyGeneration.GenerateRandomKey(20);
            string base32Secret = Base32Encoding.ToString(secretKeyBytes);
            string encryptedSecret = ProtectTotpSecret(base32Secret);

            await _credentialMapper.UpdateTotpSecretAsync(userId, encryptedSecret);

            return base32Secret;
        }

        // FR-1.5: new secret replaces the old one immediately, TotpEnabled flips off until
        // the new authenticator is verified
        public async Task<string?> RegenerateTotpAsync(Guid userId, string currentPassword)
        {
            var credentials = await _credentialMapper.FindCredentialByUserIdAsync(userId);
            if (credentials == null) return null;

            if (!BCrypt.Net.BCrypt.Verify(currentPassword, credentials.PasswordHash))
            {
                return null;
            }

            byte[] secretKeyBytes = KeyGeneration.GenerateRandomKey(20);
            string base32Secret = Base32Encoding.ToString(secretKeyBytes);
            string encryptedSecret = ProtectTotpSecret(base32Secret);

            await _credentialMapper.UpdateTotpSecretAsync(userId, encryptedSecret);
            await _credentialMapper.SetTotpEnabledAsync(userId, false);

            // SFR-1.12: TOTP regeneration kills every existing session
            if (_sessionMapper is not null) await _sessionMapper.RevokeAllForUserAsync(userId);

            await AppendAuditAsync(
                AuditEventType.TOTP_REGENERATED,
                AuditSeverity.HIGH,
                userId,
                "TOTP secret regenerated after password re-authentication.");

            return base32Secret;
        }

        public async Task<bool> ChangePasswordAsync(Guid userId, string oldPassword, string newPassword)
        {
            var credentials = await _credentialMapper.FindCredentialByUserIdAsync(userId);
            if (credentials == null) return false;

            bool isValidOld = BCrypt.Net.BCrypt.Verify(oldPassword, credentials.PasswordHash);
            if (!isValidOld) return false;

            string newHash = BCrypt.Net.BCrypt.HashPassword(newPassword, BcryptWorkFactor);
            await _credentialMapper.UpdatePasswordHashAsync(userId, newHash);

            // SFR-1.12 / GSR-1.4: password change signs out all other sessions
            if (_sessionMapper is not null) await _sessionMapper.RevokeAllForUserAsync(userId);
            return true;
        }

        private async Task<RateLimitCounter> GetOrCreateRateLimitAsync(string scopeKey, ActionType actionType, int windowMinutes)
        {
            var existing = await _rateLimitMapper.FindCountersAsync(scopeKey, actionType.ToString());

            if (existing != null)
            {
                if (DateTimeOffset.UtcNow > existing.ExpiresAt)
                {
                    existing.AttemptCount = 0;
                    existing.WindowStartAt = DateTimeOffset.UtcNow;
                    existing.ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(windowMinutes);
                }
                return existing;
            }

            return new RateLimitCounter
            {
                RateLimitCounterId = Guid.NewGuid(),
                ScopeKey = scopeKey,
                ActionType = actionType,
                ScopeType = scopeKey.StartsWith("ip:") ? ScopeType.IP
                    : scopeKey.StartsWith("totp:") ? ScopeType.USER
                    : ScopeType.EMAIL,
                AttemptCount = 0,
                WindowStartAt = DateTimeOffset.UtcNow,
                ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(windowMinutes)
            };
        }
    }
}