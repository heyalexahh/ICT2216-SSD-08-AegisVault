using System;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Threading.Tasks;
using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Controls;
using AegisVault.Api.Domain.Entities.Audit;
using AegisVault.Api.Domain.Entities.App;
using AegisVault.Api.Services.App;
using BCrypt.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace AegisVault.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class WebPortalController : ControllerBase
    {
        private const string SessionCookieName = "aegis_session";
        private const string PendingCookieName = "aegis_pending";

        private readonly AuthenticationControl _authControl;
        private readonly UserSessionControl _sessionControl;
        private readonly UserAccountControl _accountControl;
        private readonly AccountRecoveryControl _recoveryControl;
        private readonly IUserCredentialMapper _credentialMapper;
        private readonly AuditLogControl _auditLogControl;

        public WebPortalController(
            AuthenticationControl authControl,
            UserSessionControl sessionControl,
            UserAccountControl accountControl,
            AccountRecoveryControl recoveryControl,
            IUserCredentialMapper credentialMapper,
            AuditLogControl auditLogControl)
        {
            _authControl = authControl;
            _sessionControl = sessionControl;
            _accountControl = accountControl;
            _recoveryControl = recoveryControl;
            _credentialMapper = credentialMapper;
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
            try
            {
                var user = await _accountControl.CreateUserAccountAsync(request.Email, request.DisplayName, request.Password);
                return Ok(new { UserId = user.UserId, Message = "Registration successful." });
            }
            catch (InvalidOperationException)
            {
                // Distinguish between "email is already fully registered" and "email started
                // registering but never completed TOTP setup" — the second case is a common UX
                // dead-end where users don't realise they can just sign in to finish setup.
                var existing = await _accountControl.GetUserProfileAsync(request.Email);
                if (existing is not null)
                {
                    var credentials = await _credentialMapper.FindCredentialByUserIdAsync(existing.UserId);
                    if (credentials is not null && !credentials.TotpEnabled)
                    {
                        return BadRequest(new
                        {
                            Error = "An account with this email exists but two-factor setup wasn't completed. Sign in with your password to finish setting up two-factor authentication.",
                        });
                    }
                }
                return BadRequest(new { Error = "An account with this email already exists." });
            }
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginRequest request)
        {
            if (!IsValidEmail(request.Email))
            {
                // Same generic wording as a wrong-credentials response so an invalid-format
                // probe doesn't reveal that the endpoint even bothered to check.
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

            // Password ok — always issue a short-lived pending token, never a full session.
            // A full aegis_session is only minted by /verify-totp after the TOTP factor is
            // proven. This is what makes 2FA mandatory: an attacker with a valid password can
            // only reach /totp-setup and /verify-totp, nothing else, until they prove TOTP.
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
                    // NFSR-6.1 rate limit hit. Safe to be explicit: the limit is counted per
                    // requested email regardless of account existence, so a 429 reveals nothing
                    // about whether the account is real.
                    return StatusCode(StatusCodes.Status429TooManyRequests,
                        new { Error = "Too many recovery requests for this email. Try again later." });
                }
            }
            // Always the same response — do not leak account existence or format validity.
            return Ok(new { Message = "If your account exists, a recovery code has been sent to your email." });
        }

        [HttpPost("verify-reset-code")]
        public async Task<IActionResult> VerifyResetCode([FromBody] VerifyResetCodeRequest request)
        {
            if (!IsValidEmail(request.Email))
            {
                return BadRequest(new { Error = "Invalid or expired recovery code." });
            }
            // Try email-OTP first, then backup-code lookup. We do NOT consume the backup code
            // here — the actual consume happens inside reset-password. Verify is just a
            // pre-check so the UI can tell the user "your code is fine, now set a new password"
            // before they've typed one.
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
            // SFR-1.13: accept either a valid email one-time code OR a valid unused backup code.
            // Try the email-OTP path first (numeric, cheap SHA-256 lookup); fall back to the
            // backup-code path (10 alphanumeric, bcrypt enumeration) only when the code itself
            // didn't match — a PasswordReused outcome means the factor was already proven, so
            // there's nothing to gain from the second lookup.
            var outcome = await _recoveryControl.ResetPasswordAsync(request.Email, request.Code, request.NewPassword);
            if (outcome == PasswordResetOutcome.InvalidCode)
            {
                outcome = await _recoveryControl.ResetPasswordWithBackupCodeAsync(request.Email, request.Code.Trim().ToUpperInvariant(), request.NewPassword);
            }
            return outcome switch
            {
                PasswordResetOutcome.Success => Ok(new { Message = "Password has been reset successfully." }),
                // Safe to be specific here: this branch is only reachable with a proven recovery factor.
                PasswordResetOutcome.PasswordReused => BadRequest(new { Error = "Your new password must be different from your current password." }),
                _ => BadRequest(new { Error = "Invalid or expired recovery code." }),
            };
        }


        // -----------------------------------------
        // TOTP setup + verification (aegis_pending cookie flow)
        // -----------------------------------------

        // Displays the QR code + manual entry key for the setup wizard. Accepts the pending
        // cookie only — the full session cookie is never held while TOTP is unverified.
        // Idempotent: repeat calls return the same secret while TotpEnabled=false. Refuses
        // once TOTP is already enabled (which is only possible with a fresh pending cookie
        // from a subsequent login, so this is really an anti-footgun guard).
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

        // Handles both login-completion and initial setup — same code path, because
        // VerifyTotpAsync flips TotpEnabled=true on the first successful verification.
        [HttpPost("verify-totp")]
        public async Task<IActionResult> VerifyTotp([FromBody] VerifyTotpRequest request)
        {
            if (!Request.Cookies.TryGetValue(PendingCookieName, out var pendingToken) || string.IsNullOrEmpty(pendingToken))
            {
                return Unauthorized(new { Error = "Sign in again." });
            }
            return await CompletePendingLoginAsync(pendingToken, request.Code);
        }

        // Reads and validates the pending cookie. Returns (userId, jti) on success or null.
        // On invalid/expired token, clears the cookie so the browser doesn't keep resending it.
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

            // Snapshot TotpEnabled state BEFORE verification so we can detect the first-setup
            // moment (was false → true) and auto-issue backup codes in the same response.
            var credsBefore = await _credentialMapper.FindCredentialByUserIdAsync(pendingUserId);
            var wasFirstSetup = credsBefore is not null && !credsBefore.TotpEnabled;

            // Try the TOTP first (6-digit numeric), then fall back to backup code (10 alphanumeric).
            // Detection is by shape: exactly 6 ASCII digits → TOTP; anything else → backup code path.
            bool ok = LooksLikeTotp(code)
                ? await _authControl.VerifyTotpAsync(pendingUserId, code)
                : await _recoveryControl.VerifyAndConsumeBackupCodeAsync(pendingUserId, code.Trim().ToUpperInvariant());
            if (!ok)
            {
                var failedUser = await _accountControl.GetUserProfileByIdAsync(pendingUserId);
                await TryAuditAsync(AuditEventType.LOGIN_FAILURE, AuditSeverity.HIGH, "Second-factor verification failed.", pendingUserId, failedUser?.Role.ToString(), AuditTargetType.USER_ACCOUNT, pendingUserId, new Dictionary<string, string?>
                {
                    ["reason"] = LooksLikeTotp(code) ? "BAD_TOTP" : "BAD_BACKUP_CODE",
                });
                return BadRequest(new { Error = "Invalid verification code." });
            }

            var user = await _accountControl.GetUserProfileByIdAsync(pendingUserId);
            if (user is null)
            {
                ClearPendingCookie();
                return Unauthorized();
            }

            // Issue backup codes exactly once, at the moment the user first completes TOTP setup.
            // Later logins (TotpEnabled was already true) don't regenerate them — that would be
            // both surprising and would silently invalidate the ones the user saved earlier.
            string[]? backupCodes = null;
            if (wasFirstSetup)
            {
                backupCodes = await _recoveryControl.GenerateBackupCodesAsync(pendingUserId);
                await TryAuditAsync(AuditEventType.TOTP_REGENERATED, AuditSeverity.MEDIUM, "Two-factor authenticator secret generated during setup.", user.UserId, user.Role.ToString(), AuditTargetType.USER_ACCOUNT, user.UserId, new Dictionary<string, string?>
                {
                    ["reason"] = "INITIAL_TOTP_SETUP",
                });
            }

            // Revoke the pending session row and issue the full one atomically-enough — order matters
            // only for the "immediately revoked" edge case, which the middleware would reject anyway.
            await _sessionControl.RevokeSessionByJwtIdAsync(pendingJti);

            var sessionToken = await _sessionControl.CreateUserSessionAsync(
                user.UserId,
                user.Role,
                ClientType.WEB,
                HttpContext.Connection.RemoteIpAddress,
                Request.Headers.UserAgent.ToString());

            ClearPendingCookie();
            SetSessionCookie(sessionToken);

            await TryAuditAsync(AuditEventType.LOGIN_SUCCESS, AuditSeverity.LOW, "User completed two-factor sign-in.", user.UserId, user.Role.ToString(), AuditTargetType.USER_ACCOUNT, user.UserId, new Dictionary<string, string?>
            {
                ["clientType"] = ClientType.WEB.ToString(),
            });
            await TryAuditAsync(AuditEventType.SESSION_CREATED, AuditSeverity.LOW, "User session created after successful two-factor sign-in.", user.UserId, user.Role.ToString(), AuditTargetType.SESSION, user.UserId, new Dictionary<string, string?>
            {
                ["clientType"] = ClientType.WEB.ToString(),
            });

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
            var success = await _authControl.ChangePasswordAsync(userId.Value, request.OldPassword, request.NewPassword);
            if (!success)
            {
                return BadRequest(new { Error = "Old password is incorrect." });
            }
            await TryAuditAsync(AuditEventType.PASSWORD_CHANGED, AuditSeverity.MEDIUM, "User password changed.", userId.Value, User.FindFirst(ClaimTypes.Role)?.Value, AuditTargetType.USER_ACCOUNT, userId.Value, new Dictionary<string, string?>
            {
                ["reason"] = "SELF_SERVICE_PASSWORD_CHANGE",
            });
            return Ok(new { Message = "Password changed successfully." });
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
            var userId = GetAuthenticatedUserId();
            await TryAuditAsync(AuditEventType.SESSION_REVOKED, AuditSeverity.LOW, "User session revoked by logout.", userId ?? Guid.Empty, User.FindFirst(ClaimTypes.Role)?.Value, AuditTargetType.SESSION, userId, new Dictionary<string, string?>
            {
                ["jwtIdHash"] = string.IsNullOrWhiteSpace(jti) ? null : Sha256Hex(jti),
            });
            ClearSessionCookie();
            return Ok(new { Message = "Logged out successfully." });
        }


        // -----------------------------------------
        // Private Helpers
        // -----------------------------------------

        // Mirrors the frontend's email regex — accepts anything that has a non-whitespace
        // local part, an @, a non-whitespace domain, a dot, and a non-whitespace TLD.
        // Not RFC-perfect; the goal is to reject obviously-bad input and let SMTP validate
        // the rest at delivery time.
        private static bool IsValidEmail(string? email)
        {
            if (string.IsNullOrWhiteSpace(email)) return false;
            return System.Text.RegularExpressions.Regex.IsMatch(
                email,
                @"^[^\s@]+@[^\s@]+\.[^\s@]+$",
                System.Text.RegularExpressions.RegexOptions.CultureInvariant,
                TimeSpan.FromMilliseconds(200));
        }

        // Mirrors the frontend passwordRules AND enforces NFSR-1.1 (12–128 chars). Frontend rules
        // are a UX hint; this is the actual gate — never rely on the client to check password
        // strength, since anyone with curl / Burp can bypass it.
        private const string PasswordRequirementsMessage =
            "Password must be 12–128 characters, include uppercase, lowercase, a digit, and a symbol, and must not be a commonly-known password.";

        // SFR-1.3: compact denylist of passwords that satisfy the character-class rules but are
        // well-known to be weak. Case-insensitive match against the whole password. This is
        // defence-in-depth, not comprehensive — for real production, plug in the Pwned Passwords
        // k-anonymity API or ship a longer list. Matches focus on 12+ char variants that would
        // pass the class rules above.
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

        private Guid? GetAuthenticatedUserId()
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                ?? User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
            return Guid.TryParse(userIdClaim, out var userId) ? userId : null;
        }

        private async Task TryAuditAsync(AuditEventType eventType, AuditSeverity severity, string summary, Guid actorId, string? actorRole, AuditTargetType? targetType, Guid? targetId, IReadOnlyDictionary<string, string?> metadata)
        {
            try
            {
                await _auditLogControl.AppendAsync(new AuditEventRequest(
                    eventType,
                    severity,
                    summary,
                    new AuditActorContext(actorId, actorRole),
                    new AuditTargetContext(targetType, targetId),
                    new AuditMetadataContext(
                        HttpContext.Connection.RemoteIpAddress?.ToString(),
                        Request.Headers.UserAgent.ToString(),
                        null,
                        metadata)),
                    HttpContext.RequestAborted);
            }
            catch
            {
                // Authentication/logout responses should not expose audit persistence failures.
            }
        }

        private static string Sha256Hex(string value)
        {
            var bytes = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(value));
            return Convert.ToHexString(bytes).ToLowerInvariant();
        }

        private static string FormatManualKey(string secret)
        {
            // Group the base32 secret into 4-char blocks for easier manual entry.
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
    // -----------------------------------------
    public record RegisterRequest(string Email, string DisplayName, string Password);
    public record LoginRequest(string Email, string Password);
    public record ForgotPasswordRequest(string Email);
    public record VerifyResetCodeRequest(string Email, string Code);
    public record ResetPasswordRequest(string Email, string Code, string NewPassword);
    public record VerifyTotpRequest(string Code);
    public record ChangePasswordRequest(string OldPassword, string NewPassword);
}
