using AegisVault.Api.Domain.Controls;
using AegisVault.Api.Domain.Entities.App;
using AegisVault.Api.Middleware;
using AegisVault.Api.Services.App;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace AegisVault.Api.Controllers;

// FR-6.1 / FR-6.2 admin endpoints. ADMINISTRATOR-only, enforced server-side (FSR-5.1),
// and no access to audit/transactions/wallets/recipients (SFR-6.1)
[ApiController]
[Route("api/admin")]
// AdminActionAuditFilter audits every mutating action here automatically (FR-6.2), so a
// new admin endpoint can't go unlogged by forgetting an emit call.
[Authorize(Roles = "ADMINISTRATOR")]
[ServiceFilter(typeof(AdminActionAuditFilter))]
public class AdminController : BaseApiController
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

    // FR-6.1: list users + account status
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

    // FR-6.2: disable account
    [HttpPost("users/{userId:guid}/disable")]
    public Task<IActionResult> Disable(Guid userId)
        => RunAccountAction(() => _adminControl.DisableAccountAsync(userId, GetAdminId()));

    // FR-6.2: re-enable account
    [HttpPost("users/{userId:guid}/enable")]
    public Task<IActionResult> Enable(Guid userId)
        => RunAccountAction(() => _adminControl.EnableAccountAsync(userId, GetAdminId()));

    // FR-6.2: unlock account
    [HttpPost("users/{userId:guid}/unlock")]
    public Task<IActionResult> Unlock(Guid userId)
        => RunAccountAction(() => _adminControl.UnlockAccountAsync(userId, GetAdminId()));

    // FR-6.2: force a password reset, reuses the normal emailed-OTP recovery flow
    [HttpPost("users/{userId:guid}/force-password-reset")]
    public async Task<IActionResult> ForcePasswordReset(Guid userId)
    {
        try
        {
            var target = await _adminControl.GetManageableUserAsync(userId);
            // admin-initiated, so skip the NFSR-6.1 per-email rate limit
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

    // shared error mapping for disable/enable/unlock (the filter audits the success)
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

    // log the real error server-side, return a generic body so nothing leaks
    private ObjectResult HandleUnexpected(Exception ex)
    {
        _logger.LogError(ex, "Unhandled error in admin endpoint.");
        return StatusCode(StatusCodes.Status500InternalServerError, new { error = "An unexpected error occurred." });
    }

    // the authenticated admin's own user id (BaseApiController does the claim lookup)
    private Guid GetAdminId() => GetAuthenticatedUserId() ?? Guid.Empty;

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
