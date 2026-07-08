using System;
using System.ComponentModel.DataAnnotations;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Threading.Tasks;
using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Controls;
using AegisVault.Api.Domain.Entities.App;
using AegisVault.Api.Domain.Interfaces;
using AegisVault.Api.Domain.Services;
using AegisVault.Api.Services.App;
using BCrypt.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using AuditEventType = AegisVault.Api.Domain.Entities.Audit.AuditEventType;
using AuditSeverity = AegisVault.Api.Domain.Entities.Audit.AuditSeverity;
using AuditTargetType = AegisVault.Api.Domain.Entities.Audit.AuditTargetType;

namespace AegisVault.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class WebPortalController : BaseApiController
    {
        private const string SessionCookieName = "aegis_session";
        private const string PendingCookieName = "aegis_pending";

        private readonly AuthenticationControl _authControl;
        private readonly UserSessionControl _sessionControl;
        private readonly UserAccountControl _accountControl;
        private readonly AccountRecoveryControl _recoveryControl;
        private readonly iUserCredentialMapper _credentialMapper;
        private readonly iPwnedPasswordClient _pwnedPasswordClient;
        private readonly AuditLogControl? _auditLogControl;
        private readonly iNotificationSender _notification;

        public WebPortalController(
            AuthenticationControl authControl,
            UserSessionControl sessionControl,
            UserAccountControl accountControl,
            AccountRecoveryControl recoveryControl,
            iUserCredentialMapper credentialMapper,
            iPwnedPasswordClient pwnedPasswordClient,
            iNotificationSender notification,
            AuditLogControl? auditLogControl = null)
        {
            _authControl = authControl;
            _sessionControl = sessionControl;
            _accountControl = accountControl;
            _recoveryControl = recoveryControl;
            _credentialMapper = credentialMapper;
            _pwnedPasswordClient = pwnedPasswordClient;
            _notification = notification;
            _auditLogControl = auditLogControl;
        }

        // -----------------------------------------
        // Public Endpoints (No Authentication Required)
        // -----------------------------------------

        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] RegisterRequest request)
        {
            if (!IsValidEmail(request.Email))
            {
                return BadRequest(new { Error = "Enter a valid email address." });
            }
            if (string.IsNullOrWhiteSpace(request.DisplayName))
            {
                return BadRequest(new { Error = "Enter your display name." });
            }
            if (!IsValidPassword(request.Password))
            {
                return BadRequest(new { Error = PasswordRequirementsMessage });
            }
            if (await _pwnedPasswordClient.IsPwnedAsync(request.Password))
            {
                return BadRequest(new { Error = PasswordBreachedMessage });
            }
            try
            {
                var user = await _accountControl.CreateUserAccountAsync(request.Email, request.DisplayName, request.Password);
                return Ok(new { UserId = user.UserId, Message = "Registration successful." });
            }
            catch (InvalidOperationException)
            {
                // Don't leak whether the email is already taken — keeps enumeration off the table.
                // People who forgot they registered can hit login or the recovery page instead.
                return BadRequest(new { Error = "Registration could not be completed. If you already have an account, try signing in or use account recovery." });
            }
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginRequest request)
        {
            if (!IsValidEmail(request.Email))
            {
                // same generic message as bad credentials so we don't leak anything
                return Unauthorized(new { Error = "Invalid email or password." });
            }
            var result = await _authControl.AuthenticateAsync(
                request.Email,
                request.Password,
                HttpContext.Connection.RemoteIpAddress?.ToString() ?? "0.0.0.0");

            if (!result.IsAuthenticated)
            {
                return Unauthorized(new { Error = result.ErrorMessage });
            }

            var user = await _accountControl.GetUserProfileAsync(request.Email);
            if (user is null)
            {
                return Unauthorized(new { Error = "Invalid email or password." });
            }

            await _accountControl.UpdateLastLoginAsync(request.Email);

            var credentials = await _credentialMapper.FindCredentialByUserIdAsync(user.UserId);
            var totpEnabled = credentials?.TotpEnabled ?? false;

            // password ok, but only hand out a short-lived pending token here.
            // the full session only comes from /verify-totp, so 2FA can't be skipped
            var pendingToken = await _sessionControl.CreatePendingAuthAsync(
                user.UserId,
                ClientType.WEB,
                HttpContext.Connection.RemoteIpAddress,
                Request.Headers.UserAgent.ToString());
            SetPendingCookie(pendingToken);
            return Ok(new
            {
                totpRequired = true,
                mustCompleteSetup = !totpEnabled,
            });
        }

        [HttpPost("forgot-password")]
        public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request)
        {
            if (IsValidEmail(request.Email))
            {
                var allowed = await _recoveryControl.InitiatePasswordResetAsync(request.Email);
                if (!allowed)
                {
                    // NFSR-6.1 rate limit. counted per email whether the account exists or not,
                    // so the 429 leaks nothing
                    return StatusCode(StatusCodes.Status429TooManyRequests,
                        new { Error = "Too many recovery requests for this email. Try again later." });
                }
            }
            // always the same response so we don't leak whether the account exists
            return Ok(new { Message = "If your account exists, a recovery code has been sent to your email." });
        }

        [HttpPost("verify-reset-code")]
        public async Task<IActionResult> VerifyResetCode([FromBody] VerifyResetCodeRequest request)
        {
            if (!IsValidEmail(request.Email))
            {
                return BadRequest(new { Error = "Invalid or expired recovery code." });
            }
            // cap how many codes can be tried here so the OTP can't be brute-forced
            if (await _recoveryControl.IsRecoveryVerificationThrottledAsync(request.Email))
            {
                return StatusCode(StatusCodes.Status429TooManyRequests,
                    new { Error = "Too many attempts. Please wait and try again." });
            }
            // pre-check only, don't consume the backup code here. reset-password does the actual consume
            var valid = await _recoveryControl.VerifyResetCodeAsync(request.Email, request.Code);
            if (!valid)
            {
                var user = await _accountControl.GetUserProfileAsync(request.Email);
                if (user is not null)
                {
                    var candidate = request.Code.Trim().ToUpperInvariant();
                    var active = await _recoveryControl.PeekActiveBackupCodesAsync(user.UserId);
                    foreach (var bcode in active)
                    {
                        if (BCrypt.Net.BCrypt.Verify(candidate, bcode.CodeHash))
                        {
                            valid = true;
                            break;
                        }
                    }
                }
            }
            if (!valid)
            {
                return BadRequest(new { Error = "Invalid or expired recovery code." });
            }
            return Ok(new { Message = "Recovery code verified." });
        }

        [HttpPost("reset-password")]
        public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request)
        {
            if (!IsValidEmail(request.Email))
            {
                return BadRequest(new { Error = "Invalid or expired recovery code." });
            }
            if (!IsValidPassword(request.NewPassword))
            {
                return BadRequest(new { Error = PasswordRequirementsMessage });
            }
            if (await _pwnedPasswordClient.IsPwnedAsync(request.NewPassword))
            {
                return BadRequest(new { Error = PasswordBreachedMessage });
            }
            // same guessing cap as verify-reset-code, since this endpoint also checks a code
            if (await _recoveryControl.IsRecoveryVerificationThrottledAsync(request.Email))
            {
                return StatusCode(StatusCodes.Status429TooManyRequests,
                    new { Error = "Too many attempts. Please wait and try again." });
            }
            // SFR-1.13: email OTP or an unused backup code both work here.
            // try the cheap OTP lookup first, only fall back to the bcrypt backup-code path on no match
            var outcome = await _recoveryControl.ResetPasswordAsync(request.Email, request.Code, request.NewPassword);
            if (outcome == PasswordResetOutcome.InvalidCode)
            {
                outcome = await _recoveryControl.ResetPasswordWithBackupCodeAsync(request.Email, request.Code.Trim().ToUpperInvariant(), request.NewPassword);
            }
            if (outcome == PasswordResetOutcome.Success)
            {
                // FR-5.3: email the owner that recovery happened. audit entry gets written
                // inside AccountRecoveryControl (FR-7.1)
                var recoveredUser = await _accountControl.GetUserProfileAsync(request.Email);
                if (recoveredUser is not null)
                {
                    await _notification.SendEmailNotificationAsync(
                        recoveredUser.UserId,
                        NotificationEventType.ACCOUNT_RECOVERY,
                        "AegisVault: your password was reset",
                        "Your AegisVault password was just reset using an account-recovery code and all active sessions were signed out. " +
                        "If this wasn't you, contact support and secure your email account.",
                        HttpContext.RequestAborted);
                }
            }
            return outcome switch
            {
                PasswordResetOutcome.Success => Ok(new { Message = "Password has been reset successfully." }),
                // ok to be specific, only reachable with a valid recovery code
                PasswordResetOutcome.PasswordReused => BadRequest(new { Error = "Your new password must be different from your current password." }),
                _ => BadRequest(new { Error = "Invalid or expired recovery code." }),
            };
        }


        // -----------------------------------------
        // TOTP setup + verification (aegis_pending cookie flow)
        // -----------------------------------------

        // QR code + manual key for the setup wizard. pending cookie only,
        // returns the same secret on repeat calls until TOTP is enabled
        [HttpGet("totp-setup")]
        public async Task<IActionResult> TotpSetup()
        {
            var pending = ReadPendingContext();
            if (pending is null) return Unauthorized();

            var user = await _accountControl.GetUserProfileByIdAsync(pending.Value.userId);
            if (user is null) return Unauthorized();

            try
            {
                var secret = await _authControl.EnableTotpAsync(pending.Value.userId);
                var manualKey = FormatManualKey(secret);
                var otpauthUri = $"otpauth://totp/AegisVault:{Uri.EscapeDataString(user.Email)}?secret={secret}&issuer=AegisVault&algorithm=SHA1&digits=6&period=30";
                return Ok(new { secret, manualKey, otpauthUri });
            }
            catch (InvalidOperationException ex)
            {
                return Conflict(new { Error = ex.Message });
            }
        }

        // handles first-time setup and normal login the same way, VerifyTotpAsync
        // flips TotpEnabled on the first success
        [HttpPost("verify-totp")]
        public async Task<IActionResult> VerifyTotp([FromBody] VerifyTotpRequest request)
        {
            if (!Request.Cookies.TryGetValue(PendingCookieName, out var pendingToken) || string.IsNullOrEmpty(pendingToken))
            {
                return Unauthorized(new { Error = "Sign in again." });
            }
            return await CompletePendingLoginAsync(pendingToken, request.Code);
        }

        // clears the cookie on a bad token so the browser stops resending it
        private (Guid userId, string jti)? ReadPendingContext()
        {
            if (!Request.Cookies.TryGetValue(PendingCookieName, out var token) || string.IsNullOrEmpty(token))
            {
                return null;
            }
            var validation = _sessionControl.ValidatePendingToken(token);
            if (validation is null)
            {
                ClearPendingCookie();
                return null;
            }
            return validation;
        }

        private async Task<IActionResult> CompletePendingLoginAsync(string pendingToken, string code)
        {
            var validation = _sessionControl.ValidatePendingToken(pendingToken);
            if (validation is null)
            {
                ClearPendingCookie();
                return Unauthorized(new { Error = "Sign in again." });
            }

            var (pendingUserId, pendingJti) = validation.Value;

            // snapshot TotpEnabled before verifying so we know if this was first-time setup
            // (backup codes get issued below in the same response)
            var credsBefore = await _credentialMapper.FindCredentialByUserIdAsync(pendingUserId);
            var wasFirstSetup = credsBefore is not null && !credsBefore.TotpEnabled;

            // exactly 6 digits = TOTP, anything else gets treated as a backup code
            bool ok = LooksLikeTotp(code)
                ? await _authControl.VerifyTotpAsync(pendingUserId, code)
                : await _recoveryControl.VerifyAndConsumeBackupCodeAsync(pendingUserId, code.Trim().ToUpperInvariant());
            if (!ok)
            {
                return BadRequest(new { Error = "Invalid verification code." });
            }

            var user = await _accountControl.GetUserProfileByIdAsync(pendingUserId);
            if (user is null)
            {
                ClearPendingCookie();
                return Unauthorized();
            }

            // backup codes only get issued once, on first setup. regenerating every login
            // would silently invalidate the ones the user already saved
            string[]? backupCodes = null;
            if (wasFirstSetup)
            {
                backupCodes = await _recoveryControl.GenerateBackupCodesAsync(pendingUserId);
            }

            // revoke the pending session first, then mint the real one
            await _sessionControl.RevokeSessionByJwtIdAsync(pendingJti);

            var sessionToken = await _sessionControl.CreateUserSessionAsync(
                user.UserId,
                user.Role,
                ClientType.WEB,
                HttpContext.Connection.RemoteIpAddress,
                Request.Headers.UserAgent.ToString());

            ClearPendingCookie();
            SetSessionCookie(sessionToken);

            return Ok(new
            {
                user = new
                {
                    id = user.UserId,
                    email = user.Email,
                    displayName = user.DisplayName,
                    role = user.Role,
                    status = user.AccountStatus,
                },
                backupCodes,
            });
        }

        private static bool LooksLikeTotp(string? code)
        {
            if (string.IsNullOrEmpty(code) || code.Length != 6) return false;
            foreach (var ch in code)
            {
                if (ch < '0' || ch > '9') return false;
            }
            return true;
        }

        // FR-1.4: current user's profile + security settings
        [Authorize]
        [HttpGet("me")]
        public async Task<IActionResult> Me()
        {
            var userId = GetAuthenticatedUserId();
            if (userId is null) return Unauthorized();

            var user = await _accountControl.GetUserProfileByIdAsync(userId.Value);
            if (user is null) return Unauthorized();

            var credentials = await _credentialMapper.FindCredentialByUserIdAsync(userId.Value);
            return Ok(new
            {
                id = user.UserId,
                email = user.Email,
                displayName = user.DisplayName,
                role = user.Role,
                status = user.AccountStatus,
                createdAt = user.CreatedAt,
                lastLoginAt = user.LastLoginAt,
                security = new
                {
                    totpEnabled = credentials?.TotpEnabled ?? false,
                    passwordChangedAt = credentials?.PasswordChangedAt,
                    totpRotatedAt = credentials?.TotpRotatedAt,
                },
            });
        }

        [Authorize]
        [HttpPost("change-password")]
        public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request)
        {
            var userId = GetAuthenticatedUserId();
            if (userId is null) return Unauthorized();

            if (!IsValidPassword(request.NewPassword))
            {
                return BadRequest(new { Error = PasswordRequirementsMessage });
            }
            if (await _pwnedPasswordClient.IsPwnedAsync(request.NewPassword))
            {
                return BadRequest(new { Error = PasswordBreachedMessage });
            }

            // SFR-1.11: credential changes require both factors - password AND a live TOTP code
            if (!await _authControl.VerifyTotpAsync(userId.Value, request.TotpCode))
            {
                return BadRequest(new { Error = "Re-authentication failed." });
            }
            var success = await _authControl.ChangePasswordAsync(userId.Value, request.OldPassword, request.NewPassword);
            if (!success)
            {
                return BadRequest(new { Error = "Re-authentication failed." });
            }

            await _auditLogControl.AppendSafeAsync(
                AuditEventType.PASSWORD_CHANGED,
                AuditSeverity.MEDIUM,
                "Password changed after re-authentication.",
                userId.Value,
                User.FindFirst(ClaimTypes.Role)?.Value ?? "USER",
                AuditTargetType.USER_ACCOUNT,
                userId.Value,
                null,
                HttpContext.RequestAborted);
            await _notification.SendInAppNotificationAsync(
                userId.Value,
                NotificationEventType.PASSWORD_CHANGED,
                "Password changed",
                "Your account password was changed. If this wasn't you, recover your account immediately.",
                HttpContext.RequestAborted);

            return Ok(new { Message = "Password changed successfully." });
        }

        // FR-1.5: regenerate TOTP after password re-auth. TotpEnabled stays off
        // until the new device is verified
        [Authorize]
        [HttpPost("replace-totp")]
        public async Task<IActionResult> ReplaceTotp([FromBody] ReplaceTotpRequest request)
        {
            var userId = GetAuthenticatedUserId();
            if (userId is null) return Unauthorized();

            var user = await _accountControl.GetUserProfileByIdAsync(userId.Value);
            if (user is null) return Unauthorized();

            // SFR-1.11: verify a code from the CURRENT authenticator before replacing it
            if (!await _authControl.VerifyTotpAsync(userId.Value, request.TotpCode))
            {
                return BadRequest(new { Error = "Re-authentication failed." });
            }
            var secret = await _authControl.RegenerateTotpAsync(userId.Value, request.Password);
            if (secret is null)
            {
                return BadRequest(new { Error = "Re-authentication failed." });
            }

            await _notification.SendInAppNotificationAsync(
                userId.Value,
                NotificationEventType.TOTP_REGENERATED,
                "Authenticator replaced",
                "Your two-factor authenticator was regenerated. Scan the new QR code before your next sign-in.",
                HttpContext.RequestAborted);

            var manualKey = FormatManualKey(secret);
            var otpauthUri = $"otpauth://totp/AegisVault:{Uri.EscapeDataString(user.Email)}?secret={secret}&issuer=AegisVault&algorithm=SHA1&digits=6&period=30";
            return Ok(new { secret, manualKey, otpauthUri });
        }

        // FR-1.5: confirm the new authenticator now instead of waiting for the next login
        [Authorize]
        [HttpPost("confirm-totp")]
        public async Task<IActionResult> ConfirmTotp([FromBody] VerifyTotpRequest request)
        {
            var userId = GetAuthenticatedUserId();
            if (userId is null) return Unauthorized();

            var ok = await _authControl.VerifyTotpAsync(userId.Value, request.Code);
            if (!ok)
            {
                return BadRequest(new { Error = "Invalid verification code." });
            }
            return Ok(new { Message = "Authenticator confirmed." });
        }

        // FR-1.5 / FR-1.6: regenerate backup codes after password re-auth, wipes any unused ones
        [Authorize]
        [HttpPost("regenerate-backup-codes")]
        public async Task<IActionResult> RegenerateBackupCodes([FromBody] ReplaceTotpRequest request)
        {
            var userId = GetAuthenticatedUserId();
            if (userId is null) return Unauthorized();

            // SFR-1.11: both factors required to mint new backup codes
            if (!await _authControl.VerifyTotpAsync(userId.Value, request.TotpCode))
            {
                return BadRequest(new { Error = "Re-authentication failed." });
            }
            var credentials = await _credentialMapper.FindCredentialByUserIdAsync(userId.Value);
            if (credentials is null || !BCrypt.Net.BCrypt.Verify(request.Password, credentials.PasswordHash))
            {
                return BadRequest(new { Error = "Re-authentication failed." });
            }

            var backupCodes = await _recoveryControl.GenerateBackupCodesAsync(userId.Value);

            await _auditLogControl.AppendSafeAsync(
                AuditEventType.TOTP_REGENERATED,
                AuditSeverity.MEDIUM,
                "Backup codes regenerated after password re-authentication.",
                userId.Value,
                User.FindFirst(ClaimTypes.Role)?.Value ?? "USER",
                AuditTargetType.USER_ACCOUNT,
                userId.Value,
                null,
                HttpContext.RequestAborted);

            return Ok(new { backupCodes });
        }

        [Authorize]
        [HttpPost("logout")]
        public async Task<IActionResult> Logout()
        {
            var jti = User.FindFirst(JwtRegisteredClaimNames.Jti)?.Value;
            if (!string.IsNullOrEmpty(jti))
            {
                await _sessionControl.RevokeSessionByJwtIdAsync(jti);
            }
            ClearSessionCookie();
            return Ok(new { Message = "Logged out successfully." });
        }

        // FR-1.4: the account's live sessions, so the owner can spot a sign-in they don't recognise
        [Authorize]
        [HttpGet("sessions")]
        public async Task<IActionResult> Sessions()
        {
            var userId = GetAuthenticatedUserId();
            if (userId is null) return Unauthorized();

            var currentJti = User.FindFirst(JwtRegisteredClaimNames.Jti)?.Value;
            var sessions = await _sessionControl.GetActiveSessionsAsync(userId.Value);
            return Ok(sessions.Select(session => ToSessionResponse(session, currentJti)).ToList());
        }

        // sign out one of the other devices. the control scopes the delete to the caller, so you
        // can only end your own sessions and can't probe ids that aren't yours
        [Authorize]
        [HttpPost("sessions/{sessionId:guid}/revoke")]
        public async Task<IActionResult> RevokeSession(Guid sessionId)
        {
            var userId = GetAuthenticatedUserId();
            if (userId is null) return Unauthorized();

            var revoked = await _sessionControl.RevokeSessionAsync(sessionId, userId.Value);
            if (!revoked) return NotFound(new { Error = "Session not found." });
            return Ok(new { Message = "Session signed out." });
        }

        // pull a rough browser/OS out of the stored user-agent; the session we're currently on is
        // flagged by matching the jti so the UI can label it and hide its "sign out" button
        private static SessionResponse ToSessionResponse(UserSession session, string? currentJti)
        {
            var agent = session.UserAgent ?? string.Empty;
            var browser = agent.Contains("Firefox", StringComparison.OrdinalIgnoreCase) ? "Firefox"
                : agent.Contains("Edg", StringComparison.OrdinalIgnoreCase) ? "Edge"
                : agent.Contains("Chrome", StringComparison.OrdinalIgnoreCase) ? "Chrome"
                : agent.Contains("Safari", StringComparison.OrdinalIgnoreCase) ? "Safari"
                : "Unknown browser";
            var os = agent.Contains("Windows", StringComparison.OrdinalIgnoreCase) ? "Windows"
                : agent.Contains("Mac OS", StringComparison.OrdinalIgnoreCase) || agent.Contains("Macintosh", StringComparison.OrdinalIgnoreCase) ? "macOS"
                : agent.Contains("Android", StringComparison.OrdinalIgnoreCase) ? "Android"
                : agent.Contains("iPhone", StringComparison.OrdinalIgnoreCase) || agent.Contains("iPad", StringComparison.OrdinalIgnoreCase) ? "iOS"
                : agent.Contains("Linux", StringComparison.OrdinalIgnoreCase) ? "Linux"
                : "Unknown OS";
            var current = !string.IsNullOrEmpty(currentJti) && session.JwtId == currentJti;
            return new SessionResponse(
                session.SessionId.ToString(),
                browser,
                os,
                current ? "This device" : session.IpAddress?.ToString() ?? "Unknown",
                current ? "Current session" : session.IssuedAt.ToString("yyyy-MM-dd HH:mm 'UTC'"),
                current);
        }


        // -----------------------------------------
        // Private Helpers
        // -----------------------------------------

        // same regex as the frontend. not RFC-perfect, just rejects obviously bad input
        private static bool IsValidEmail(string? email)
        {
            if (string.IsNullOrWhiteSpace(email)) return false;
            return System.Text.RegularExpressions.Regex.IsMatch(
                email,
                @"^[^\s@]+@[^\s@]+\.[^\s@]+$",
                System.Text.RegularExpressions.RegexOptions.CultureInvariant,
                TimeSpan.FromMilliseconds(200));
        }

        // NFSR-1.1: server-side password gate, the frontend rules are just a UX hint
        private const string PasswordRequirementsMessage =
            "Password must be 12–128 characters, include uppercase, lowercase, a digit, and a symbol, and must not be a commonly-known password.";

        // SFR-1.3: distinct message for a password that passes the rules but appears in a known
        // breach corpus (via HIBP). Kept separate so the user knows to pick a different one.
        private const string PasswordBreachedMessage =
            "This password has appeared in a known data breach. Please choose a different password.";

        // SFR-1.3: small denylist of weak passwords that still pass the class rules.
        // Defence-in-depth alongside the Have I Been Pwned breach check (IsPwnedAsync) already
        // used in registration, recovery and password change.
        private static readonly HashSet<string> PasswordDenylist = new(StringComparer.OrdinalIgnoreCase)
        {
            "Password12345!", "Password12345@", "Password1234!!", "Password1!23456", "Passw0rd!Passw0rd!",
            "Welcome12345!", "Welcome1234!!", "Welcome123456!", "Welcome@123456", "Welcome1!Welcome1!",
            "Qwerty12345!", "Qwerty123456!", "Qwerty@12345",
            "Letmein12345!", "Letmein123456!", "Letmein!12345",
            "Admin12345!!", "Admin123456!!", "Admin@123456",
            "Iloveyou1234!", "Iloveyou@123!", "Monkey123456!", "Dragon123456!",
            "Football1234!", "Baseball123!!", "Superman123!!", "Batman12345!!",
            "Sunshine1234!", "Princess1234!",
            "Aegisvault123!", "AegisVault1234!", "AegisVault123456!",
        };

        private static bool IsValidPassword(string? password)
        {
            if (string.IsNullOrEmpty(password)) return false;
            if (password.Length < 12 || password.Length > 128) return false;
            bool hasUpper = false, hasLower = false, hasDigit = false, hasSymbol = false;
            foreach (var ch in password)
            {
                if (char.IsUpper(ch)) hasUpper = true;
                else if (char.IsLower(ch)) hasLower = true;
                else if (char.IsDigit(ch)) hasDigit = true;
                else hasSymbol = true;
            }
            if (!(hasUpper && hasLower && hasDigit && hasSymbol)) return false;
            if (PasswordDenylist.Contains(password)) return false;
            return true;
        }

        private void SetSessionCookie(string token)
        {
            Response.Cookies.Append(SessionCookieName, token, new CookieOptions
            {
                HttpOnly = true,
                Secure = Request.IsHttps,
                SameSite = SameSiteMode.Strict,
                Expires = DateTimeOffset.UtcNow.AddHours(2),
                Path = "/",
            });
        }

        private void ClearSessionCookie()
        {
            Response.Cookies.Delete(SessionCookieName, new CookieOptions
            {
                HttpOnly = true,
                Secure = Request.IsHttps,
                SameSite = SameSiteMode.Strict,
                Path = "/",
            });
        }

        private void SetPendingCookie(string token)
        {
            Response.Cookies.Append(PendingCookieName, token, new CookieOptions
            {
                HttpOnly = true,
                Secure = Request.IsHttps,
                SameSite = SameSiteMode.Strict,
                Expires = DateTimeOffset.UtcNow.AddMinutes(5),
                Path = "/",
            });
        }

        private void ClearPendingCookie()
        {
            Response.Cookies.Delete(PendingCookieName, new CookieOptions
            {
                HttpOnly = true,
                Secure = Request.IsHttps,
                SameSite = SameSiteMode.Strict,
                Path = "/",
            });
        }

        private static string FormatManualKey(string secret)
        {
            // 4-char blocks so the secret is easier to type manually
            var chunks = new System.Text.StringBuilder();
            for (int i = 0; i < secret.Length; i += 4)
            {
                if (i > 0) chunks.Append(' ');
                chunks.Append(secret.AsSpan(i, Math.Min(4, secret.Length - i)));
            }
            return chunks.ToString();
        }
    }

    // -----------------------------------------
    // Data Transfer Objects (DTOs)
    // FSR-2.1: [ApiController] auto-rejects requests that fail these DataAnnotations with a 400.
    // The controls still re-validate (password policy, email format) as the real gate.
    // -----------------------------------------
    public record RegisterRequest(
        [Required, EmailAddress, StringLength(254)] string Email,
        [Required, StringLength(100, MinimumLength = 1)] string DisplayName,
        [Required, StringLength(128, MinimumLength = 12)] string Password);

    public record LoginRequest(
        [Required, EmailAddress, StringLength(254)] string Email,
        [Required, StringLength(128)] string Password);

    public record ForgotPasswordRequest([Required, EmailAddress, StringLength(254)] string Email);

    public record VerifyResetCodeRequest(
        [Required, EmailAddress, StringLength(254)] string Email,
        [Required, StringLength(64, MinimumLength = 6)] string Code);

    public record ResetPasswordRequest(
        [Required, EmailAddress, StringLength(254)] string Email,
        [Required, StringLength(64, MinimumLength = 6)] string Code,
        [Required, StringLength(128, MinimumLength = 12)] string NewPassword);

    public record VerifyTotpRequest([Required, StringLength(16, MinimumLength = 6)] string Code);

    public record ChangePasswordRequest(
        [Required, StringLength(128)] string OldPassword,
        [Required, StringLength(128, MinimumLength = 12)] string NewPassword,
        [Required, StringLength(6, MinimumLength = 6)] string TotpCode);

    public record ReplaceTotpRequest(
        [Required, StringLength(128)] string Password,
        [Required, StringLength(6, MinimumLength = 6)] string TotpCode);
 
    // shape matches the frontend's ActiveSession so the SPA can use it as-is
    public sealed record SessionResponse(
        string Id,
        string Browser,
        string OperatingSystem,
        string ApproximateLocation,
        string LastActive,
        bool Current);
}