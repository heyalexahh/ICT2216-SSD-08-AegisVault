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
    // handles the lockout side). Restores PENDING_VERIFICATION instead of ACTIVE when the
    // user never completed TOTP verification, so an admin disable/enable cycle cannot
    // launder an unverified account into a verified one (SFR-1.4).
    public async Task<UserAccount> EnableAccountAsync(Guid targetUserId, Guid actingAdminId)
    {
        var target = await GetManageableUserAsync(targetUserId);

        target.AccountStatus = await RestoredStatusAsync(targetUserId);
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
            target.AccountStatus = await RestoredStatusAsync(targetUserId);
            target.UpdatedAt = DateTimeOffset.UtcNow;
            await _userAccountMapper.UpdateAsync(target);
        }

        await _credentialMapper.UpdateLockedUntilAsync(targetUserId, null);
        await _credentialMapper.UpdateFailedLoginCountAsync(targetUserId, 0);

        return target;
    }

    // The status an account should return to when re-enabled or unlocked. ACTIVE only if the
    // user has a verified TOTP factor, otherwise back to PENDING_VERIFICATION (SFR-1.4).
    private async Task<AccountStatus> RestoredStatusAsync(Guid targetUserId)
    {
        var credentials = await _credentialMapper.FindCredentialByUserIdAsync(targetUserId);
        return credentials?.TotpEnabled == true ? AccountStatus.ACTIVE : AccountStatus.PENDING_VERIFICATION;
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
