using System;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Threading.Tasks;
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

        private readonly AuthenticationControl _authControl;
        private readonly UserSessionControl _sessionControl;
        private readonly UserAccountControl _accountControl;
        private readonly AccountRecoveryControl _recoveryControl;

        public WebPortalController(
            AuthenticationControl authControl,
            UserSessionControl sessionControl,
            UserAccountControl accountControl,
            AccountRecoveryControl recoveryControl)
        {
            _authControl = authControl;
            _sessionControl = sessionControl;
            _accountControl = accountControl;
            _recoveryControl = recoveryControl;
        }

        // -----------------------------------------
        // Public Endpoints (No Authentication Required)
        // -----------------------------------------

        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] RegisterRequest request)
        {
            try
            {
                var user = await _accountControl.CreateUserAccountAsync(request.Email, request.DisplayName, request.Password);
                return Ok(new { UserId = user.UserId, Message = "Registration successful." });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { Error = ex.Message });
            }
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginRequest request)
        {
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

            var token = await _sessionControl.CreateUserSessionAsync(
                user.UserId,
                user.Role,
                ClientType.WEB,
                HttpContext.Connection.RemoteIpAddress,
                Request.Headers.UserAgent.ToString());

            SetSessionCookie(token);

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

        [HttpPost("forgot-password")]
        public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request)
        {
            await _recoveryControl.InitiatePasswordResetAsync(request.Email);
            // Always the same response — do not leak account existence.
            return Ok(new { Message = "If your account exists, a recovery code has been sent to your email." });
        }

        [HttpPost("verify-reset-code")]
        public async Task<IActionResult> VerifyResetCode([FromBody] VerifyResetCodeRequest request)
        {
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
                var otpauthUri = $"otpauth://totp/AegisVault:{Uri.EscapeDataString(user.Email)}?secret={secret}&issuer=AegisVault";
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

        [Authorize]
        [HttpPost("verify-totp")]
        public async Task<IActionResult> VerifyTotp([FromBody] VerifyTotpRequest request)
        {
            var userId = GetAuthenticatedUserId();
            if (userId is null) return Unauthorized();

            var isValid = await _authControl.VerifyTotpAsync(userId.Value, request.Code);
            if (!isValid)
            {
                return BadRequest(new { Error = "Invalid verification code." });
            }
            return Ok(new { IsValid = true });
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
