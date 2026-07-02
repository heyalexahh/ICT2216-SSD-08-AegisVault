using System;
using System.Security.Claims;
using System.Threading.Tasks;
using AegisVault.Api.Domain.Entities.App;
using AegisVault.Api.Services.App;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AegisVault.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class WebPortalController : ControllerBase
    {
        private readonly AuthenticationControl _authControl;
        private readonly UserSessionControl _sessionControl;
        private readonly UserAccountControl _accountControl;
        private readonly AccountRecoveryControl _recoveryControl;
        // private readonly EmailService _emailService; // Concrete email service

        public WebPortalController(
            AuthenticationControl authControl,
            UserSessionControl sessionControl,
            UserAccountControl accountControl,
            AccountRecoveryControl recoveryControl
            // EmailService emailService
            )
        {
            _authControl = authControl;
            _sessionControl = sessionControl;
            _accountControl = accountControl;
            _recoveryControl = recoveryControl;
            // _emailService = emailService;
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
            // 1. Authenticate the user credentials
            var result = await _authControl.AuthenticateAsync(request.Email, request.Password, HttpContext.Connection.RemoteIpAddress?.ToString() ?? "0.0.0.0");
            
            if (!result.IsAuthenticated)
            {
                return Unauthorized(new { Error = result.ErrorMessage });
            }

            // 2. Update the user's last login timestamp
            await _accountControl.UpdateLastLoginAsync(request.Email);

            // 3. Create a User Session and return the JWT token
            // For now, we assume "WEB" client. In a real app, you'd detect this from headers.
            var token = await _sessionControl.CreateUserSessionAsync(
                result.UserId!.Value, 
                ClientType.WEB, 
                HttpContext.Connection.RemoteIpAddress,
                Request.Headers.UserAgent.ToString());

            return Ok(new { AccessToken = token });
        }

        [HttpPost("forgot-password")]
        public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request)
        {
            // This returns a string for testing. In real production, this method just returns "OK" 
            // and the email service runs in the background.
            var code = await _recoveryControl.InitiatePasswordResetAsync(request.Email);
            
            // Because we injected the concrete EmailService, we can use it here.
            // await _emailService.SendPasswordResetCodeAsync(request.Email, code);

            return Ok(new { Message = "If your account exists, a recovery code has been sent to your email." });
        }

        [HttpPost("reset-password")]
        public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request)
        {
            // Verify the code and reset the password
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

        [Authorize]
        [HttpPost("enable-totp")]
        public async Task<IActionResult> EnableTotp()
        {
            var userId = GetAuthenticatedUserId();
            if (userId == null) return Unauthorized();

            var secret = await _authControl.EnableTotpAsync(userId.Value);
            return Ok(new { TotpSecret = secret });
        }

        [Authorize]
        [HttpPost("verify-totp")]
        public async Task<IActionResult> VerifyTotp([FromBody] VerifyTotpRequest request)
        {
            var userId = GetAuthenticatedUserId();
            if (userId == null) return Unauthorized();

            var isValid = await _authControl.VerifyTotpAsync(userId.Value, request.Code);
            return Ok(new { IsValid = isValid });
        }

        [Authorize]
        [HttpPost("change-password")]
        public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request)
        {
            var userId = GetAuthenticatedUserId();
            if (userId == null) return Unauthorized();

            var success = await _authControl.ChangePasswordAsync(userId.Value, request.OldPassword, request.NewPassword);
            if (!success)
            {
                return BadRequest(new { Error = "Old password is incorrect." });
            }

            return Ok(new { Message = "Password changed successfully." });
        }

        [Authorize]
        [HttpPost("logout")]
        public async Task<IActionResult> Logout([FromBody] LogoutRequest request)
        {
            var userId = GetAuthenticatedUserId();
            if (userId == null) return Unauthorized();

            // We use the UML's Delete(sessionId) method to invalidate the session
            bool revoked = await _sessionControl.RevokeSessionAsync(request.SessionId);
            if (!revoked)
            {
                return NotFound(new { Error = "Session not found or already expired." });
            }

            return Ok(new { Message = "Logged out successfully." });
        }


        // -----------------------------------------
        // Private Helpers
        // -----------------------------------------

        // Helper to extract the UserId from the ASP.NET Core Bearer JWT token
        private Guid? GetAuthenticatedUserId()
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (Guid.TryParse(userIdClaim, out var userId))
            {
                return userId;
            }
            return null;
        }
    }

    // -----------------------------------------
    // Data Transfer Objects (DTOs)
    // -----------------------------------------
    public record RegisterRequest(string Email, string DisplayName, string Password);
    public record LoginRequest(string Email, string Password);
    public record ForgotPasswordRequest(string Email);
    public record ResetPasswordRequest(string Email, string Code, string NewPassword);
    public record VerifyTotpRequest(string Code);
    public record ChangePasswordRequest(string OldPassword, string NewPassword);
    public record LogoutRequest(Guid SessionId);
}