using AegisVault.Api.Domain.Entities.App;
using AegisVault.Api.Services.App;
using AegisVault.Tests.Fakes;
using Microsoft.AspNetCore.DataProtection;
using OtpNet;
using Xunit;

namespace AegisVault.Tests.Domain.Controls;

// FR-1.5 TOTP/password management. SFR-1.4: first TOTP verify activates a pending account.
// SFR-1.11: TOTP regeneration requires the current password. SFR-1.12: TOTP regeneration and
// password change revoke all existing sessions.
public class AuthenticationControlTotpTests
{
    private const string Password = "CorrectHorseBattery1!";

    private readonly FakeUserAccountMapper _accounts = new();
    private readonly FakeUserCredentialMapper _credentials = new();
    private readonly FakeRateLimitCountersMapper _rateLimits = new();
    private readonly FakeSessionMapper _sessions = new();
    private readonly IDataProtectionProvider _dataProtection = new EphemeralDataProtectionProvider();

    private AuthenticationControl CreateControl()
        => new(_accounts, _credentials, _rateLimits, _dataProtection,
            configuration: null, auditLogControl: null, secretProtector: null, sessionMapper: _sessions);

    private Guid SeedUser(AccountStatus status = AccountStatus.PENDING_VERIFICATION, bool totpEnabled = false)
    {
        var userId = Guid.NewGuid();
        _accounts.Seed(new UserAccount
        {
            UserId = userId,
            Email = $"u-{userId:N}@aegis.local",
            Role = UserRole.USER,
            AccountStatus = status,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        });
        _credentials.Seed(new UserCredentials
        {
            CredentialId = Guid.NewGuid(),
            UserId = userId,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(Password),
            TotpEnabled = totpEnabled,
        });
        return userId;
    }

    // ---- enable + verify ----

    [Fact]
    public async Task EnableThenVerifyWithValidCode_EnablesTotpAndActivatesPendingAccount()
    {
        var control = CreateControl();
        var userId = SeedUser(AccountStatus.PENDING_VERIFICATION);

        var secret = await control.EnableTotpAsync(userId);
        var code = new Totp(Base32Encoding.ToBytes(secret)).ComputeTotp();
        var verified = await control.VerifyTotpAsync(userId, code);

        Assert.True(verified);
        Assert.True(_credentials.Get(userId)!.TotpEnabled);
        Assert.Equal(AccountStatus.ACTIVE, (await _accounts.FindByIdAsync(userId))!.AccountStatus);
    }

    [Fact]
    public async Task VerifyTotpAsync_WrongCode_ReturnsFalse()
    {
        var control = CreateControl();
        var userId = SeedUser();
        var secret = await control.EnableTotpAsync(userId);
        var valid = new Totp(Base32Encoding.ToBytes(secret)).ComputeTotp();
        var wrong = valid == "000000" ? "111111" : "000000";

        Assert.False(await control.VerifyTotpAsync(userId, wrong));
    }

    [Fact]
    public async Task VerifyTotpAsync_NoTotpConfigured_ReturnsFalse()
    {
        var control = CreateControl();
        var userId = SeedUser(); // no EnableTotpAsync, so no secret stored

        Assert.False(await control.VerifyTotpAsync(userId, "123456"));
    }

    [Fact]
    public async Task EnableTotpAsync_AlreadyEnabled_Throws()
    {
        var control = CreateControl();
        var userId = SeedUser(totpEnabled: true);

        await Assert.ThrowsAsync<InvalidOperationException>(() => control.EnableTotpAsync(userId));
    }

    // ---- regenerate (SFR-1.11 / SFR-1.12) ----

    [Fact]
    public async Task RegenerateTotpAsync_CorrectPassword_ReplacesSecretDisablesTotpAndRevokesSessions()
    {
        var control = CreateControl();
        var userId = SeedUser(AccountStatus.ACTIVE, totpEnabled: true);
        _sessions.Seed(new UserSession { SessionId = Guid.NewGuid(), UserId = userId, JwtId = "j1" });

        var secret = await control.RegenerateTotpAsync(userId, Password);

        Assert.False(string.IsNullOrEmpty(secret));
        Assert.False(_credentials.Get(userId)!.TotpEnabled);
        Assert.All(_sessions.SessionsFor(userId), s => Assert.NotNull(s.RevokedAt));
    }

    [Fact]
    public async Task RegenerateTotpAsync_WrongPassword_ReturnsNullAndKeepsSessions()
    {
        var control = CreateControl();
        var userId = SeedUser(AccountStatus.ACTIVE, totpEnabled: true);
        _sessions.Seed(new UserSession { SessionId = Guid.NewGuid(), UserId = userId, JwtId = "j1" });

        var secret = await control.RegenerateTotpAsync(userId, "wrong-password");

        Assert.Null(secret);
        Assert.All(_sessions.SessionsFor(userId), s => Assert.Null(s.RevokedAt));
    }

    // ---- change password (SFR-1.12) ----

    [Fact]
    public async Task ChangePasswordAsync_CorrectOldPassword_UpdatesHashAndRevokesSessions()
    {
        var control = CreateControl();
        var userId = SeedUser(AccountStatus.ACTIVE);
        _sessions.Seed(new UserSession { SessionId = Guid.NewGuid(), UserId = userId, JwtId = "j1" });

        var ok = await control.ChangePasswordAsync(userId, Password, "New-Password-123!");

        Assert.True(ok);
        Assert.True(BCrypt.Net.BCrypt.Verify("New-Password-123!", _credentials.Get(userId)!.PasswordHash));
        Assert.All(_sessions.SessionsFor(userId), s => Assert.NotNull(s.RevokedAt));
    }

    [Fact]
    public async Task ChangePasswordAsync_WrongOldPassword_ReturnsFalseAndKeepsPassword()
    {
        var control = CreateControl();
        var userId = SeedUser(AccountStatus.ACTIVE);

        var ok = await control.ChangePasswordAsync(userId, "wrong-old", "New-Password-123!");

        Assert.False(ok);
        Assert.True(BCrypt.Net.BCrypt.Verify(Password, _credentials.Get(userId)!.PasswordHash));
    }
}
