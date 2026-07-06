using AegisVault.Api.Domain.Entities.App;
using AegisVault.Api.Services.App;
using AegisVault.Tests.Fakes;
using Xunit;

namespace AegisVault.Tests.Domain.Controls;

// FR-1.1 registration / FR-1.4 profile. SFR-1.1: no duplicate emails. SFR-1.4: account stays
// PENDING_VERIFICATION until TOTP is proven. FSR-1.2: passwords are bcrypt-hashed, never plaintext.
public class UserAccountControlTests
{
    private readonly FakeUserAccountMapper _accounts = new();

    private UserAccountControl CreateControl() => new(_accounts);

    private void SeedUser(string email, AccountStatus status = AccountStatus.ACTIVE)
        => _accounts.Seed(new UserAccount
        {
            UserId = Guid.NewGuid(),
            Email = email,
            DisplayName = "Existing",
            Role = UserRole.USER,
            AccountStatus = status,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        });

    [Fact]
    public async Task CreateUserAccountAsync_NewEmail_CreatesPendingUserWithBcryptHashedPassword()
    {
        const string password = "Sup3rSecret!Pass";

        var user = await CreateControl().CreateUserAccountAsync("new@aegis.local", "New User", password);

        Assert.Equal(AccountStatus.PENDING_VERIFICATION, user.AccountStatus);
        Assert.Equal(UserRole.USER, user.Role);
        Assert.NotNull(user.Credentials);
        Assert.NotEqual(password, user.Credentials!.PasswordHash);
        Assert.True(BCrypt.Net.BCrypt.Verify(password, user.Credentials.PasswordHash));
        Assert.False(user.Credentials.TotpEnabled);
    }

    [Fact]
    public async Task CreateUserAccountAsync_DuplicateEmail_Throws()
    {
        SeedUser("taken@aegis.local");

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateControl().CreateUserAccountAsync("taken@aegis.local", "Dup", "Sup3rSecret!Pass"));
    }

    [Fact]
    public async Task GetUserProfileByIdAsync_ReturnsSeededAccount()
    {
        var account = new UserAccount
        {
            UserId = Guid.NewGuid(),
            Email = "byid@aegis.local",
            Role = UserRole.USER,
            AccountStatus = AccountStatus.ACTIVE,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        };
        _accounts.Seed(account);

        var result = await CreateControl().GetUserProfileByIdAsync(account.UserId);

        Assert.NotNull(result);
        Assert.Equal("byid@aegis.local", result!.Email);
    }

    [Fact]
    public async Task GetUserProfileByIdAsync_UnknownId_ReturnsNull()
    {
        Assert.Null(await CreateControl().GetUserProfileByIdAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task UpdateProfileAsync_ChangesDisplayName()
    {
        SeedUser("me@aegis.local");

        var updated = await CreateControl().UpdateProfileAsync("me@aegis.local", null, "Renamed");

        Assert.True(updated);
        Assert.Equal("Renamed", (await _accounts.FindByUsernameAsync("me@aegis.local"))!.DisplayName);
    }

    [Fact]
    public async Task UpdateProfileAsync_EmailCollidesWithAnotherUser_ReturnsFalse()
    {
        SeedUser("me@aegis.local");
        SeedUser("other@aegis.local");

        var updated = await CreateControl().UpdateProfileAsync("me@aegis.local", "other@aegis.local", null);

        Assert.False(updated);
    }

    [Fact]
    public async Task UpdateAccountStatusAsync_UpdatesStatus()
    {
        SeedUser("lockme@aegis.local");

        var updated = await CreateControl().UpdateAccountStatusAsync("lockme@aegis.local", AccountStatus.LOCKED);

        Assert.True(updated);
        Assert.Equal(AccountStatus.LOCKED, (await _accounts.FindByUsernameAsync("lockme@aegis.local"))!.AccountStatus);
    }

    [Fact]
    public async Task UpdateAccountStatusAsync_UnknownUser_ReturnsFalse()
    {
        Assert.False(await CreateControl().UpdateAccountStatusAsync("ghost@aegis.local", AccountStatus.DISABLED));
    }
}
