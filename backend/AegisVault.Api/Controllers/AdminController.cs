using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;
using AegisVault.Api.Domain.Controls;
using AegisVault.Api.Domain.Entities.App;
using AegisVault.Api.Services.App;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace AegisVault.Api.Controllers;

// Admin account-management surface (FR-6.1 / FR-6.2). Every action is ADMINISTRATOR-only and enforced server-side (FSR-5.1). The controller deliberately exposes nothing about audit logs, transactions, wallets, or trusted recipients (SFR-6.1).
[ApiController]
[Route("api/admin")]
[Authorize(Roles = "ADMINISTRATOR")]
public class AdminController : ControllerBase
{
    private readonly AdminUserManagementControl _adminControl;
    private readonly AccountRecoveryControl _recoveryControl;
    private readonly ILogger<AdminController> _logger;

    public AdminController(
        AdminUserManagementControl adminControl,
        AccountRecoveryControl recoveryControl,
        ILogger<AdminController> logger)
    {
        _adminControl = adminControl;
        _recoveryControl = recoveryControl;
        _logger = logger;
    }

    // FR-6.1 — list users and their account status.
    [HttpGet("users")]
    public async Task<ActionResult<IReadOnlyList<AdminUserSummaryResponse>>> ListUsers()
    {
        try
        {
            var users = await _adminControl.ListUsersAsync();
            return Ok(users.Select(ToSummary).ToList());
        }
        catch (Exception ex)
        {
            return HandleUnexpected(ex);
        }
    }

    // FR-6.2 — disable a user account.
    [HttpPost("users/{userId:guid}/disable")]
    public Task<IActionResult> Disable(Guid userId)
        => RunAccountAction(() => _adminControl.DisableAccountAsync(userId, GetAdminId()));

    // FR-6.2 — re-enable a user account.
    [HttpPost("users/{userId:guid}/enable")]
    public Task<IActionResult> Enable(Guid userId)
        => RunAccountAction(() => _adminControl.EnableAccountAsync(userId, GetAdminId()));

    // FR-6.2 — unlock a user account.
    [HttpPost("users/{userId:guid}/unlock")]
    public Task<IActionResult> Unlock(Guid userId)
        => RunAccountAction(() => _adminControl.UnlockAccountAsync(userId, GetAdminId()));

    // FR-6.2 — force a password reset. The control runs the USER-only guard and returns the target, then the existing emailed-OTP recovery flow is triggered here.
    [HttpPost("users/{userId:guid}/force-password-reset")]
    public async Task<IActionResult> ForcePasswordReset(Guid userId)
    {
        try
        {
            var target = await _adminControl.GetManageableUserAsync(userId);
            // Admin-initiated: bypasses the NFSR-6.1 per-email rate limit and does not consume
            // the user's own self-service quota.
            await _recoveryControl.InitiatePasswordResetAsync(target.Email, isAdminInitiated: true);
            return Ok(new { message = "Password reset initiated." });
        }
        catch (KeyNotFoundException)
        {
            return NotFound(new { error = "User not found." });
        }
        catch (InvalidOperationException)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { error = "This account cannot be managed." });
        }
        catch (Exception ex)
        {
            return HandleUnexpected(ex);
        }
    }

    // Shared runner for the disable/enable/unlock actions, which share the same return shape and error mapping.
    private async Task<IActionResult> RunAccountAction(Func<Task<UserAccount>> action)
    {
        try
        {
            var account = await action();
            return Ok(ToSummary(account));
        }
        catch (KeyNotFoundException)
        {
            return NotFound(new { error = "User not found." });
        }
        catch (InvalidOperationException)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { error = "This account cannot be managed." });
        }
        catch (Exception ex)
        {
            return HandleUnexpected(ex);
        }
    }

    // Logs the real error server-side and returns a generic body so no diagnostics leak to the client.
    private ObjectResult HandleUnexpected(Exception ex)
    {
        _logger.LogError(ex, "Unhandled error in admin endpoint.");
        return StatusCode(StatusCodes.Status500InternalServerError, new { error = "An unexpected error occurred." });
    }

    // Resolves the acting admin from the validated token, same claim as WebPortalController.
    private Guid GetAdminId()
    {
        var claim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        return Guid.TryParse(claim, out var id) ? id : Guid.Empty;
    }

    private static AdminUserSummaryResponse ToSummary(UserAccount account) => new(
        account.UserId,
        account.Email,
        account.DisplayName,
        account.Role,
        account.AccountStatus,
        account.CreatedAt,
        account.UpdatedAt,
        account.LastLoginAt);
}

public sealed record AdminUserSummaryResponse(
    Guid UserId,
    string Email,
    string? DisplayName,
    UserRole Role,
    AccountStatus AccountStatus,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? LastLoginAt);
