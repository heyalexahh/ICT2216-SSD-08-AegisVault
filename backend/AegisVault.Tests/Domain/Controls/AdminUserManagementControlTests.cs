using AegisVault.Api.Domain.Controls;
using AegisVault.Api.Domain.Entities.App;
using AegisVault.Tests.Fakes;
using Xunit;

namespace AegisVault.Tests.Domain.Controls;

public class AdminUserManagementControlTests
{
    private static readonly Guid AdminId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private readonly FakeUserAccountMapper _accounts = new();
    private readonly FakeUserCredentialMapper _credentials = new();
    private readonly FakeSessionMapper _sessions = new();

    private AdminUserManagementControl CreateControl() => new(_accounts, _credentials, _sessions);

    private UserAccount SeedAccount(UserRole role, AccountStatus status = AccountStatus.ACTIVE)
    {
        var account = new UserAccount
        {
            UserId = Guid.NewGuid(),
            Email = $"{role}-{Guid.NewGuid():N}@aegis.local",
            DisplayName = role.ToString(),
            Role = role,
            AccountStatus = status,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        };
        _accounts.Seed(account);
        return account;
    }

    private void SeedCredentials(Guid userId, bool totpEnabled, int failedLoginCount = 0, DateTimeOffset? lockedUntil = null)
    {
        _credentials.Seed(new UserCredentials
        {
            CredentialId = Guid.NewGuid(),
            UserId = userId,
            TotpEnabled = totpEnabled,
            FailedLoginCount = failedLoginCount,
            LockedUntil = lockedUntil,
        });
    }

    [Fact]
    public async Task ListUsersAsync_ReturnsAllSeededUsers()
    {
        SeedAccount(UserRole.USER);
        SeedAccount(UserRole.ADMINISTRATOR);
        SeedAccount(UserRole.AUDITOR);

        var users = await CreateControl().ListUsersAsync();

        Assert.Equal(3, users.Count);
    }

    [Fact]
    public async Task DisableAccountAsync_TargetIsUser_SetsDisabledAndRevokesAllSessions()
    {
        var user = SeedAccount(UserRole.USER);
        _sessions.Seed(new UserSession { SessionId = Guid.NewGuid(), UserId = user.UserId });
        _sessions.Seed(new UserSession { SessionId = Guid.NewGuid(), UserId = user.UserId });

        var result = await CreateControl().DisableAccountAsync(user.UserId, AdminId);

        Assert.Equal(AccountStatus.DISABLED, result.AccountStatus);
        Assert.Equal(AccountStatus.DISABLED, (await _accounts.FindByIdAsync(user.UserId))!.AccountStatus);
        Assert.All(_sessions.SessionsFor(user.UserId), s => Assert.NotNull(s.RevokedAt));
    }

    [Fact]
    public async Task DisableAccountAsync_TargetIsAdministrator_ThrowsAndLeavesAccountUnchanged()
    {
        var admin = SeedAccount(UserRole.ADMINISTRATOR);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateControl().DisableAccountAsync(admin.UserId, AdminId));

        Assert.Equal(AccountStatus.ACTIVE, (await _accounts.FindByIdAsync(admin.UserId))!.AccountStatus);
    }

    [Fact]
    public async Task DisableAccountAsync_TargetIsAuditor_Throws()
    {
        var auditor = SeedAccount(UserRole.AUDITOR);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateControl().DisableAccountAsync(auditor.UserId, AdminId));
    }

    [Fact]
    public async Task DisableAccountAsync_TargetNotFound_ThrowsKeyNotFound()
    {
        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => CreateControl().DisableAccountAsync(Guid.NewGuid(), AdminId));
    }

    [Fact]
    public async Task EnableAccountAsync_TargetIsUser_SetsActive_DoesNotTouchSessions()
    {
        var user = SeedAccount(UserRole.USER, AccountStatus.DISABLED);
        SeedCredentials(user.UserId, totpEnabled: true);
        _sessions.Seed(new UserSession { SessionId = Guid.NewGuid(), UserId = user.UserId });

        var result = await CreateControl().EnableAccountAsync(user.UserId, AdminId);

        Assert.Equal(AccountStatus.ACTIVE, result.AccountStatus);
        Assert.All(_sessions.SessionsFor(user.UserId), s => Assert.Null(s.RevokedAt));
    }

    [Fact]
    public async Task EnableAccountAsync_TotpNeverVerified_RestoresPendingVerificationNotActive()
    {
        var user = SeedAccount(UserRole.USER, AccountStatus.DISABLED);
        SeedCredentials(user.UserId, totpEnabled: false);

        var result = await CreateControl().EnableAccountAsync(user.UserId, AdminId);

        Assert.Equal(AccountStatus.PENDING_VERIFICATION, result.AccountStatus);
    }

    [Fact]
    public async Task UnlockAccountAsync_TargetIsUser_ClearsLockoutAndRestoresActive()
    {
        var user = SeedAccount(UserRole.USER, AccountStatus.LOCKED);
        SeedCredentials(user.UserId, totpEnabled: true, failedLoginCount: 5, lockedUntil: DateTimeOffset.UtcNow.AddMinutes(15));

        var result = await CreateControl().UnlockAccountAsync(user.UserId, AdminId);

        Assert.Equal(AccountStatus.ACTIVE, result.AccountStatus);
        var credentials = _credentials.Get(user.UserId)!;
        Assert.Null(credentials.LockedUntil);
        Assert.Equal(0, credentials.FailedLoginCount);
    }

    [Fact]
    public async Task UnlockAccountAsync_TotpNeverVerified_RestoresPendingVerificationNotActive()
    {
        var user = SeedAccount(UserRole.USER, AccountStatus.LOCKED);
        SeedCredentials(user.UserId, totpEnabled: false, failedLoginCount: 5);

        var result = await CreateControl().UnlockAccountAsync(user.UserId, AdminId);

        Assert.Equal(AccountStatus.PENDING_VERIFICATION, result.AccountStatus);
        Assert.Equal(0, _credentials.Get(user.UserId)!.FailedLoginCount);
    }

    [Fact]
    public async Task UnlockAccountAsync_TargetIsAdministrator_Throws()
    {
        var admin = SeedAccount(UserRole.ADMINISTRATOR, AccountStatus.LOCKED);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateControl().UnlockAccountAsync(admin.UserId, AdminId));
    }

    [Fact]
    public async Task GetManageableUserAsync_TargetIsUser_ReturnsAccount()
    {
        var user = SeedAccount(UserRole.USER);

        var result = await CreateControl().GetManageableUserAsync(user.UserId);

        Assert.Equal(user.UserId, result.UserId);
    }

    [Fact]
    public async Task GetManageableUserAsync_TargetIsAuditor_Throws()
    {
        var auditor = SeedAccount(UserRole.AUDITOR);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateControl().GetManageableUserAsync(auditor.UserId));
    }
}
