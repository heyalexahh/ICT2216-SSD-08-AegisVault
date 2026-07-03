using System;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Threading.Tasks;
using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.App;
using AegisVault.Api.Services.App;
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

        public WebPortalController(
            AuthenticationControl authControl,
            UserSessionControl sessionControl,
            UserAccountControl accountControl,
            AccountRecoveryControl recoveryControl,
            IUserCredentialMapper credentialMapper)
        {
            _authControl = authControl;
            _sessionControl = sessionControl;
            _accountControl = accountControl;
            _recoveryControl = recoveryControl;
            _credentialMapper = credentialMapper;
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

            if (totpEnabled)
            {
                // Password ok, TOTP required — issue a short-lived pending token that only
                // /verify-totp accepts. No full session cookie yet, so protected routes stay locked.
                var pendingToken = await _sessionControl.CreatePendingAuthAsync(
                    user.UserId,
                    ClientType.WEB,
                    HttpContext.Connection.RemoteIpAddress,
                    Request.Headers.UserAgent.ToString());
                SetPendingCookie(pendingToken);
                return Ok(new { totpRequired = true });
            }

            // No TOTP configured yet — could be registration auto-login, or a user who bailed
            // mid-setup and is trying to sign in again. Issue a full session so they can reach
            // /totp-setup, but tell the client to route them to setup instead of the dashboard.
            // AuthenticationControl.VerifyTotpAsync flips TotpEnabled=true on first success, at
            // which point future logins go through the pending-cookie path above.
            var sessionToken = await _sessionControl.CreateUserSessionAsync(
                user.UserId,
                user.Role,
                ClientType.WEB,
                HttpContext.Connection.RemoteIpAddress,
                Request.Headers.UserAgent.ToString());
            SetSessionCookie(sessionToken);

            return Ok(new
            {
                totpRequired = false,
                mustCompleteSetup = true,
                user = new
                {
                    id = user.UserId,
                    email = user.Email,
                    displayName = user.DisplayName,
                    role = user.Role,
                    status = user.AccountStatus,
                }
            });
        }

        [HttpPost("forgot-password")]
        public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request)
        {
            if (IsValidEmail(request.Email))
            {
                await _recoveryControl.InitiatePasswordResetAsync(request.Email);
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
            var valid = await _recoveryControl.VerifyResetCodeAsync(request.Email, request.Code);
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
            var success = await _recoveryControl.ResetPasswordAsync(request.Email, request.Code, request.NewPassword);
            if (!success)
            {
                return BadRequest(new { Error = "Invalid or expired recovery code." });
            }
            return Ok(new { Message = "Password has been reset successfully." });
        }


        // -----------------------------------------
        // Protected Endpoints (Requires Authentication)
        // -----------------------------------------

        // TotpSetupPage calls this on mount to render the QR code + manual entry key.
        // Idempotent: repeat calls during setup return the same secret; refuses once TOTP is enabled.
        [Authorize]
        [HttpGet("totp-setup")]
        public async Task<IActionResult> TotpSetup()
        {
            var userId = GetAuthenticatedUserId();
            if (userId is null) return Unauthorized();

            var user = await _accountControl.GetUserProfileByIdAsync(userId.Value);
            if (user is null) return Unauthorized();

            try
            {
                var secret = await _authControl.EnableTotpAsync(userId.Value);
                var manualKey = FormatManualKey(secret);
                var otpauthUri = $"otpauth://totp/AegisVault:{Uri.EscapeDataString(user.Email)}?secret={secret}&issuer=AegisVault&algorithm=SHA1&digits=6&period=30";
                return Ok(new { secret, manualKey, otpauthUri });
            }
            catch (InvalidOperationException ex)
            {
                return Conflict(new { Error = ex.Message });
            }
        }

        [Authorize]
        [HttpPost("enable-totp")]
        public async Task<IActionResult> EnableTotp()
        {
            var userId = GetAuthenticatedUserId();
            if (userId is null) return Unauthorized();

            var secret = await _authControl.EnableTotpAsync(userId.Value);
            return Ok(new { TotpSecret = secret });
        }

        // Two flows share this endpoint:
        //   Login-completion (aegis_pending cookie): password step already succeeded, TOTP required
        //     — verify code, swap pending cookie for full session, return the user profile.
        //   Setup (aegis_session cookie, [Authorize] semantics): initial TOTP enrolment during
        //     registration — verify code, VerifyTotpAsync flips TotpEnabled=true.
        [HttpPost("verify-totp")]
        public async Task<IActionResult> VerifyTotp([FromBody] VerifyTotpRequest request)
        {
            if (Request.Cookies.TryGetValue(PendingCookieName, out var pendingToken) && !string.IsNullOrEmpty(pendingToken))
            {
                return await CompletePendingLoginAsync(pendingToken, request.Code);
            }

            // No pending cookie — must be an authenticated setup flow.
            var userId = GetAuthenticatedUserId();
            if (userId is null) return Unauthorized();

            var isValid = await _authControl.VerifyTotpAsync(userId.Value, request.Code);
            if (!isValid)
            {
                return BadRequest(new { Error = "Invalid verification code." });
            }
            return Ok(new { IsValid = true });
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

            var isValid = await _authControl.VerifyTotpAsync(pendingUserId, code);
            if (!isValid)
            {
                return BadRequest(new { Error = "Invalid verification code." });
            }

            var user = await _accountControl.GetUserProfileByIdAsync(pendingUserId);
            if (user is null)
            {
                ClearPendingCookie();
                return Unauthorized();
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

            return Ok(new
            {
                user = new
                {
                    id = user.UserId,
                    email = user.Email,
                    displayName = user.DisplayName,
                    role = user.Role,
                    status = user.AccountStatus,
                }
            });
        }

        [Authorize]
        [HttpPost("change-password")]
        public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request)
        {
            var userId = GetAuthenticatedUserId();
            if (userId is null) return Unauthorized();

            var success = await _authControl.ChangePasswordAsync(userId.Value, request.OldPassword, request.NewPassword);
            if (!success)
            {
                return BadRequest(new { Error = "Old password is incorrect." });
            }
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
