using AegisVault.Api.Domain.Entities.App;
using AegisVault.Api.Services.App;
using AegisVault.Tests.Fakes;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace AegisVault.Tests.Domain.Controls;

// FR-1.7: lockout threshold and duration come from config, not hardcoded
public class AuthenticationControlLockoutTests
{
    private const string Password = "CorrectHorseBattery1!";

    private readonly FakeUserAccountMapper _accounts = new();
    private readonly FakeUserCredentialMapper _credentials = new();
    private readonly FakeRateLimitCountersMapper _rateLimits = new();

    private AuthenticationControl CreateControl(int maxFailedAttempts, int lockoutMinutes)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Security:Lockout:MaxFailedAttempts"] = maxFailedAttempts.ToString(),
                ["Security:Lockout:LockoutMinutes"] = lockoutMinutes.ToString(),
                // rate limit stays above the lockout threshold so lockout is what triggers
                ["Security:RateLimit:MaxAttempts"] = "100",
            })
            .Build();
        return new AuthenticationControl(_accounts, _credentials, _rateLimits, new EphemeralDataProtectionProvider(), configuration);
    }

    private UserAccount SeedUser()
    {
        var account = new UserAccount
        {
            UserId = Guid.NewGuid(),
            Email = $"user-{Guid.NewGuid():N}@aegis.local",
            DisplayName = "Test User",
            Role = UserRole.USER,
            AccountStatus = AccountStatus.ACTIVE,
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
    public async Task AccountLocksAfterConfiguredFailedAttempts()
    {
        var control = CreateControl(maxFailedAttempts: 3, lockoutMinutes: 30);
        var user = SeedUser();

        for (var attempt = 1; attempt <= 2; attempt++)
        {
            var result = await control.AuthenticateAsync(user.Email, "WrongPassword1!", "10.0.0.1");
            Assert.False(result.IsAuthenticated);
            Assert.Null(_credentials.Get(user.UserId)!.LockedUntil);
        }

        var locking = await control.AuthenticateAsync(user.Email, "WrongPassword1!", "10.0.0.1");
        Assert.False(locking.IsAuthenticated);
        var lockedUntil = _credentials.Get(user.UserId)!.LockedUntil;
        Assert.NotNull(lockedUntil);
        // 30 min lockout from config, not the old hardcoded 15
        Assert.InRange((lockedUntil.Value - DateTimeOffset.UtcNow).TotalMinutes, 25, 31);
    }

    [Fact]
    public async Task DefaultsApplyWhenConfigurationOmitted()
    {
        var control = new AuthenticationControl(_accounts, _credentials, _rateLimits, new EphemeralDataProtectionProvider());
        var user = SeedUser();

        for (var attempt = 1; attempt <= 4; attempt++)
        {
            await control.AuthenticateAsync(user.Email, "WrongPassword1!", "10.0.0.2");
            Assert.Null(_credentials.Get(user.UserId)!.LockedUntil);
        }

        await control.AuthenticateAsync(user.Email, "WrongPassword1!", "10.0.0.2");
        Assert.NotNull(_credentials.Get(user.UserId)!.LockedUntil);
    }
}
