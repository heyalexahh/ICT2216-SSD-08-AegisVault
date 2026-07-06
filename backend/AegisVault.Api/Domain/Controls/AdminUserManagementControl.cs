using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Domain.Controls;

// FR-6.1/FR-6.2 admin-only account management. admins can only touch USER accounts,
// never other admins or the auditor. AdminController audits each action to the
// tamper-evident log on success.
public class AdminUserManagementControl
{
    private readonly iUserAccountMapper _userAccountMapper;
    private readonly iUserCredentialMapper _credentialMapper;
    private readonly iSessionMapper _sessionMapper;

    public AdminUserManagementControl(
        iUserAccountMapper userAccountMapper,
        iUserCredentialMapper credentialMapper,
        iSessionMapper sessionMapper)
    {
        _userAccountMapper = userAccountMapper;
        _credentialMapper = credentialMapper;
        _sessionMapper = sessionMapper;
    }

    // FR-6.1: lists everyone; the USER-only rule limits changes, not visibility
    public Task<IReadOnlyList<UserAccount>> ListUsersAsync()
    {
        return _userAccountMapper.GetAllAsync();
    }

    // FR-6.2: disable + revoke sessions so logout is immediate, not at token expiry
    public async Task<UserAccount> DisableAccountAsync(Guid targetUserId, Guid actingAdminId)
    {
        var target = await GetManageableUserAsync(targetUserId);

        target.AccountStatus = AccountStatus.DISABLED;
        target.UpdatedAt = DateTimeOffset.UtcNow;
        await _userAccountMapper.UpdateAsync(target);

        await _sessionMapper.RevokeAllForUserAsync(targetUserId);

        return target;
    }

    // FR-6.2: re-enable. goes back to PENDING_VERIFICATION if TOTP was never verified so a
    // disable/enable cycle can't launder an unverified account into ACTIVE (SFR-1.4)
    public async Task<UserAccount> EnableAccountAsync(Guid targetUserId, Guid actingAdminId)
    {
        var target = await GetManageableUserAsync(targetUserId);

        target.AccountStatus = await RestoredStatusAsync(targetUserId);
        target.UpdatedAt = DateTimeOffset.UtcNow;
        await _userAccountMapper.UpdateAsync(target);

        return target;
    }

    // FR-6.2: unlock. counter is cleared even if status wasn't LOCKED so a stale count can't linger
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

    // ACTIVE only if TOTP is verified, otherwise back to PENDING_VERIFICATION (SFR-1.4)
    private async Task<AccountStatus> RestoredStatusAsync(Guid targetUserId)
    {
        var credentials = await _credentialMapper.FindCredentialByUserIdAsync(targetUserId);
        return credentials?.TotpEnabled == true ? AccountStatus.ACTIVE : AccountStatus.PENDING_VERIFICATION;
    }

    // enforces the USER-only rule. public because the controller reuses this check before
    // force-password-reset (FR-6.2)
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
