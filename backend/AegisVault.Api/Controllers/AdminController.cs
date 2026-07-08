using AegisVault.Api.Data.Interfaces.Audit;
using AegisVault.Api.Domain.Controls;
using AegisVault.Api.Domain.Entities.App;
using AegisVault.Api.Domain.Entities.Audit;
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
    private readonly iAuditLogMapper _auditLogMapper;
    private readonly ILogger<AdminController> _logger;

    public AdminController(
        AdminUserManagementControl adminControl,
        AccountRecoveryControl recoveryControl,
        iAuditLogMapper auditLogMapper,
        ILogger<AdminController> logger)
    {
        _adminControl = adminControl;
        _recoveryControl = recoveryControl;
        _auditLogMapper = auditLogMapper;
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

    // FR-6: recent admin actions across all accounts. Reads the audit chain (the durable record)
    // through the reader connection and returns a slim, non-sensitive projection — no hashes,
    // signatures or IPs. GETs are skipped by the audit filter, so this doesn't spam the log.
    [HttpGet("actions")]
    public async Task<ActionResult<IReadOnlyList<AdminActionRecordDto>>> GetAdminActions(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        try
        {
            var logs = await _auditLogMapper.QueryAdminActionsAsync(null, page, pageSize, cancellationToken);
            return Ok(logs.Select(ToAdminActionDto).ToList());
        }
        catch (Exception ex)
        {
            return HandleUnexpected(ex);
        }
    }

    // FR-6: admin action history for a single account (details drawer)
    [HttpGet("users/{userId:guid}/history")]
    public async Task<ActionResult<IReadOnlyList<AdminActionRecordDto>>> GetUserAdminHistory(
        Guid userId, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        try
        {
            var logs = await _auditLogMapper.QueryAdminActionsAsync(userId, page, pageSize, cancellationToken);
            return Ok(logs.Select(ToAdminActionDto).ToList());
        }
        catch (Exception ex)
        {
            return HandleUnexpected(ex);
        }
    }

    // FR-6.2: disable account. The admin's reason is bound only so AdminActionAuditFilter can
    // fold it into the audit summary; the action itself doesn't need it.
    [HttpPost("users/{userId:guid}/disable")]
    public Task<IActionResult> Disable(Guid userId, [FromBody] AdminActionReasonRequest? request = null)
        => RunAccountAction(() => _adminControl.DisableAccountAsync(userId, GetAdminId()));

    // FR-6.2: re-enable account
    [HttpPost("users/{userId:guid}/enable")]
    public Task<IActionResult> Enable(Guid userId, [FromBody] AdminActionReasonRequest? request = null)
        => RunAccountAction(() => _adminControl.EnableAccountAsync(userId, GetAdminId()));

    // FR-6.2: unlock account
    [HttpPost("users/{userId:guid}/unlock")]
    public Task<IActionResult> Unlock(Guid userId, [FromBody] AdminActionReasonRequest? request = null)
        => RunAccountAction(() => _adminControl.UnlockAccountAsync(userId, GetAdminId()));

    // FR-6.2: force a password reset, reuses the normal emailed-OTP recovery flow
    [HttpPost("users/{userId:guid}/force-password-reset")]
    public async Task<IActionResult> ForcePasswordReset(Guid userId, [FromBody] AdminActionReasonRequest? request = null)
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

    // slim, non-sensitive projection of an audit row for the admin history views
    private static AdminActionRecordDto ToAdminActionDto(AuditLog log) => new(
        log.AuditLogId,
        log.EventType.ToString(),
        log.ActorId,
        log.TargetId,
        log.EventSummary,
        log.TimestampUtc);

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

// admin-supplied justification for a mutating action; captured into the audit summary by
// AdminActionAuditFilter. Optional so reason-less callers still succeed.
public sealed record AdminActionReasonRequest(string? Reason);

// slim, admin-safe view of an audit row (FR-6). No chain hashes, signatures or IPs.
public sealed record AdminActionRecordDto(
    Guid AuditLogId,
    string EventType,
    Guid ActorId,
    Guid? TargetUserId,
    string Summary,
    DateTimeOffset OccurredAt);
