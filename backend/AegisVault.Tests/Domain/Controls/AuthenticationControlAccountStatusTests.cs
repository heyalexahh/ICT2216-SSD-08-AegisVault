using AegisVault.Api.Domain.Entities.App;
using AegisVault.Api.Services.App;
using AegisVault.Tests.Fakes;
using Microsoft.AspNetCore.DataProtection;
using Xunit;

namespace AegisVault.Tests.Domain.Controls;

<<<<<<< HEAD
// FR-6.2, SFR-1.6, SFR-1.16: disabled/locked accounts can't log in, and the error
// has to look exactly like a wrong password
=======
// A disabled or admin-locked account must not be able to log in, even with valid credentials, and the rejection must be indistinguishable from a wrong password (FR-6.2, SFR-1.6, SFR-1.16).
>>>>>>> origin/dev
public class AuthenticationControlAccountStatusTests
{
    private const string Password = "CorrectHorseBattery1!";

    private readonly FakeUserAccountMapper _accounts = new();
    private readonly FakeUserCredentialMapper _credentials = new();
    private readonly FakeRateLimitCountersMapper _rateLimits = new();

    private AuthenticationControl CreateControl()
        => new(_accounts, _credentials, _rateLimits, new EphemeralDataProtectionProvider());

    private UserAccount SeedUser(AccountStatus status)
    {
        var account = new UserAccount
        {
            UserId = Guid.NewGuid(),
            Email = $"user-{Guid.NewGuid():N}@aegis.local",
            DisplayName = "Test User",
            Role = UserRole.USER,
            AccountStatus = status,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        };
        _accounts.Seed(account);
        _credentials.Seed(new UserCredentials
        {
            CredentialId = Guid.NewGuid(),
            UserId = account.UserId,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(Password),
        });
        return account;
    }

    [Fact]
    public async Task AuthenticateAsync_DisabledAccount_RejectsValidCredentialsWithGenericError()
    {
        var user = SeedUser(AccountStatus.DISABLED);

        var result = await CreateControl().AuthenticateAsync(user.Email, Password, "10.0.0.1");

        Assert.False(result.IsAuthenticated);
        Assert.Equal("Invalid email or password.", result.ErrorMessage);
        Assert.Null(result.UserId);
    }

    [Fact]
    public async Task AuthenticateAsync_LockedStatusAccount_RejectsValidCredentialsWithGenericError()
    {
        var user = SeedUser(AccountStatus.LOCKED);

        var result = await CreateControl().AuthenticateAsync(user.Email, Password, "10.0.0.1");

        Assert.False(result.IsAuthenticated);
        Assert.Equal("Invalid email or password.", result.ErrorMessage);
    }

    [Fact]
    public async Task AuthenticateAsync_ActiveAccount_StillAuthenticates()
    {
        var user = SeedUser(AccountStatus.ACTIVE);

        var result = await CreateControl().AuthenticateAsync(user.Email, Password, "10.0.0.1");

        Assert.True(result.IsAuthenticated);
        Assert.Equal(user.UserId, result.UserId);
    }
}
