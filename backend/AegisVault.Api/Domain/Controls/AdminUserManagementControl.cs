using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Domain.Controls;

// Admin-only account management (FR-6.1 / FR-6.2). Separate from UserAccountControl,
// which handles self-service register/login/profile.
//
// Admins can only manage USER accounts, never other admins or the auditor. Audit
// logging is not wired up yet (AuditLogControl belongs to another teammate).
public class AdminUserManagementControl
{
    private readonly IUserAccountMapper _userAccountMapper;
    private readonly IUserCredentialMapper _credentialMapper;
    private readonly ISessionMapper _sessionMapper;

    public AdminUserManagementControl(
        IUserAccountMapper userAccountMapper,
        IUserCredentialMapper credentialMapper,
        ISessionMapper sessionMapper)
    {
        _userAccountMapper = userAccountMapper;
        _credentialMapper = credentialMapper;
        _sessionMapper = sessionMapper;
    }

    // FR-6.1 — view user account status. Lists all accounts; the USER-only rule only
    // limits which ones an admin can change, not what they can see.
    public Task<IReadOnlyList<UserAccount>> ListUsersAsync()
    {
        return _userAccountMapper.GetAllAsync();
    }

    // FR-6.2 — disable an account and revoke its sessions so the user is logged out now,
    // not whenever their token happens to expire.
    public async Task<UserAccount> DisableAccountAsync(Guid targetUserId, Guid actingAdminId)
    {
        var target = await GetManageableUserAsync(targetUserId);

        target.AccountStatus = AccountStatus.DISABLED;
        target.UpdatedAt = DateTimeOffset.UtcNow;
        await _userAccountMapper.UpdateAsync(target);

        await _sessionMapper.RevokeAllForUserAsync(targetUserId);

        return target;
    }

    // FR-6.2 — re-enable an account. Leaves sessions and lockout state alone (unlock
    // handles the lockout side).
    public async Task<UserAccount> EnableAccountAsync(Guid targetUserId, Guid actingAdminId)
    {
        var target = await GetManageableUserAsync(targetUserId);

        target.AccountStatus = AccountStatus.ACTIVE;
        target.UpdatedAt = DateTimeOffset.UtcNow;
        await _userAccountMapper.UpdateAsync(target);

        return target;
    }

    // FR-6.2 — unlock an account. Clears the failed-login count and lockout timer (the
    // fields the login path sets), and flips a LOCKED account back to ACTIVE. The counter
    // is always cleared, even if the status wasn't LOCKED, so a stale count can't linger.
    public async Task<UserAccount> UnlockAccountAsync(Guid targetUserId, Guid actingAdminId)
    {
        var target = await GetManageableUserAsync(targetUserId);

        if (target.AccountStatus == AccountStatus.LOCKED)
        {
            target.AccountStatus = AccountStatus.ACTIVE;
            target.UpdatedAt = DateTimeOffset.UtcNow;
            await _userAccountMapper.UpdateAsync(target);
        }

        await _credentialMapper.UpdateLockedUntilAsync(targetUserId, null);
        await _credentialMapper.UpdateFailedLoginCountAsync(targetUserId, 0);

        return target;
    }

    // Fetches the target and enforces the USER-only rule. Public because the controller
    // runs this same check before the force-password-reset flow (FR-6.2). Throwing here
    // means a rejected target never triggers a change or an email.
    public async Task<UserAccount> GetManageableUserAsync(Guid targetUserId)
    {
        var target = await _userAccountMapper.FindByIdAsync(targetUserId);
        if (target is null)
        {
            throw new KeyNotFoundException("User not found.");
        }

        if (target.Role != UserRole.USER)
        {
            throw new InvalidOperationException("Only standard user accounts can be managed by an administrator.");
        }

        return target;
    }
}
