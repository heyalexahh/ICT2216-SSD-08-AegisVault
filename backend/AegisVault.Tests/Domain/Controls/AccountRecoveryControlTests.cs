using System.Security.Cryptography;
using System.Text;
using AegisVault.Api.Domain.Entities.App;
using AegisVault.Api.Services.App;
using AegisVault.Tests.Fakes;
using Xunit;

namespace AegisVault.Tests.Domain.Controls;

// FR-1.6 account recovery. SFR-1.14: email OTP expires (<=10 min) and is single-use.
// SFR-1.15: backup codes are single-use. SFR-1.12: a successful reset revokes all sessions.
// NFSR-1.4: 10 bcrypt-hashed backup codes. NFSR-6.1: <=3 self-service resets per hour.
public class AccountRecoveryControlTests
{
    private const string Email = "recover@aegis.local";
    private const string OldPassword = "Old-Password-123!";

    private readonly FakeAccountRecoveryMapper _recovery = new();
    private readonly FakeUserAccountMapper _accounts = new();
    private readonly FakeUserCredentialMapper _credentials = new();
    private readonly FakeSessionMapper _sessions = new();
    private readonly FakeRateLimitCountersMapper _rateLimits = new();
    private readonly FakeNotificationEmailClient _email = new();

    private AccountRecoveryControl CreateControl()
        => new(_recovery, _accounts, _credentials, _sessions, _rateLimits, _email);

    private static string HashToken(string token)
    {
        using var sha256 = SHA256.Create();
        return Convert.ToBase64String(sha256.ComputeHash(Encoding.UTF8.GetBytes(token)));
    }

    private Guid SeedUserWithPassword(string password = OldPassword)
    {
        var userId = Guid.NewGuid();
        _accounts.Seed(new UserAccount
        {
            UserId = userId,
            Email = Email,
            Role = UserRole.USER,
            AccountStatus = AccountStatus.ACTIVE,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        });
        _credentials.Seed(new UserCredentials
        {
            CredentialId = Guid.NewGuid(),
            UserId = userId,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
        });
        return userId;
    }

    private RecoveryCode SeedEmailOtp(Guid userId, string code, DateTimeOffset? expiresAt = null, DateTimeOffset? consumedAt = null)
    {
        var record = new RecoveryCode
        {
            RecoveryCodeId = Guid.NewGuid(),
            UserId = userId,
            CodeType = RecoveryCodeType.EMAIL_OTP,
            CodeHash = HashToken(code),
            CreatedAt = DateTimeOffset.UtcNow,
            ExpiresAt = expiresAt ?? DateTimeOffset.UtcNow.AddMinutes(5),
            ConsumedAt = consumedAt,
        };
        _recovery.Store.Add(record);
        return record;
    }

    // ---- email OTP verification (SFR-1.14) ----

    [Fact]
    public async Task VerifyResetCodeAsync_ValidCode_ReturnsTrue()
    {
        var userId = SeedUserWithPassword();
        SeedEmailOtp(userId, "12345678");

        Assert.True(await CreateControl().VerifyResetCodeAsync(Email, "12345678"));
    }

    [Fact]
    public async Task VerifyResetCodeAsync_ExpiredCode_ReturnsFalse()
    {
        var userId = SeedUserWithPassword();
        SeedEmailOtp(userId, "12345678", expiresAt: DateTimeOffset.UtcNow.AddMinutes(-1));

        Assert.False(await CreateControl().VerifyResetCodeAsync(Email, "12345678"));
    }

    [Fact]
    public async Task VerifyResetCodeAsync_AlreadyConsumedCode_ReturnsFalse()
    {
        var userId = SeedUserWithPassword();
        SeedEmailOtp(userId, "12345678", consumedAt: DateTimeOffset.UtcNow.AddMinutes(-1));

        Assert.False(await CreateControl().VerifyResetCodeAsync(Email, "12345678"));
    }

    // ---- reset with email OTP (SFR-1.12) ----

    [Fact]
    public async Task ResetPasswordAsync_ValidCode_UpdatesPasswordConsumesCodeAndRevokesSessions()
    {
        var userId = SeedUserWithPassword();
        var code = SeedEmailOtp(userId, "12345678");
        _sessions.Seed(new UserSession { SessionId = Guid.NewGuid(), UserId = userId, JwtId = "j1" });

        var outcome = await CreateControl().ResetPasswordAsync(Email, "12345678", "Brand-New-Password-9!");

        Assert.Equal(PasswordResetOutcome.Success, outcome);
        Assert.True(BCrypt.Net.BCrypt.Verify("Brand-New-Password-9!", _credentials.Get(userId)!.PasswordHash));
        Assert.NotNull(_recovery.Store.Single(c => c.RecoveryCodeId == code.RecoveryCodeId).ConsumedAt);
        Assert.All(_sessions.SessionsFor(userId), s => Assert.NotNull(s.RevokedAt));
    }

    [Fact]
    public async Task ResetPasswordAsync_ExpiredCode_ReturnsInvalidCodeAndLeavesPassword()
    {
        var userId = SeedUserWithPassword();
        SeedEmailOtp(userId, "12345678", expiresAt: DateTimeOffset.UtcNow.AddMinutes(-1));

        var outcome = await CreateControl().ResetPasswordAsync(Email, "12345678", "Brand-New-Password-9!");

        Assert.Equal(PasswordResetOutcome.InvalidCode, outcome);
        Assert.True(BCrypt.Net.BCrypt.Verify(OldPassword, _credentials.Get(userId)!.PasswordHash));
    }

    [Fact]
    public async Task ResetPasswordAsync_ReusedPassword_ReturnsPasswordReusedWithoutConsumingCode()
    {
        var userId = SeedUserWithPassword();
        var code = SeedEmailOtp(userId, "12345678");

        var outcome = await CreateControl().ResetPasswordAsync(Email, "12345678", OldPassword);

        Assert.Equal(PasswordResetOutcome.PasswordReused, outcome);
        // The code must NOT be burned on a reuse rejection, so the user can retry with a new password.
        Assert.Null(_recovery.Store.Single(c => c.RecoveryCodeId == code.RecoveryCodeId).ConsumedAt);
    }

    // ---- backup codes (SFR-1.15, NFSR-1.4) ----

    [Fact]
    public async Task GenerateBackupCodesAsync_ProducesTenPlaintextCodesStoredAsBcryptHashes()
    {
        var userId = SeedUserWithPassword();

        var codes = await CreateControl().GenerateBackupCodesAsync(userId);

        Assert.Equal(10, codes.Length);
        var stored = _recovery.Store.Where(c => c.UserId == userId && c.CodeType == RecoveryCodeType.BACKUP_CODE).ToList();
        Assert.Equal(10, stored.Count);
        // Each stored hash verifies against exactly one plaintext code and is not the plaintext itself.
        Assert.All(codes, raw =>
        {
            Assert.DoesNotContain(_recovery.Store, c => c.CodeHash == raw);
            Assert.Contains(stored, c => BCrypt.Net.BCrypt.Verify(raw, c.CodeHash));
        });
    }

    [Fact]
    public async Task GenerateBackupCodesAsync_ReplacesPreviousActiveCodes()
    {
        var userId = SeedUserWithPassword();

        var first = await CreateControl().GenerateBackupCodesAsync(userId);
        await CreateControl().GenerateBackupCodesAsync(userId);

        // Regeneration wipes the old set, so an old code no longer verifies against any active row.
        Assert.False(await CreateControl().VerifyAndConsumeBackupCodeAsync(userId, first[0]));
    }

    [Fact]
    public async Task VerifyAndConsumeBackupCodeAsync_ValidCode_IsSingleUse()
    {
        var userId = SeedUserWithPassword();
        var codes = await CreateControl().GenerateBackupCodesAsync(userId);

        Assert.True(await CreateControl().VerifyAndConsumeBackupCodeAsync(userId, codes[0]));
        // Second use of the same code must fail (SFR-1.15).
        Assert.False(await CreateControl().VerifyAndConsumeBackupCodeAsync(userId, codes[0]));
    }

    [Fact]
    public async Task VerifyAndConsumeBackupCodeAsync_UnknownCode_ReturnsFalse()
    {
        var userId = SeedUserWithPassword();
        await CreateControl().GenerateBackupCodesAsync(userId);

        Assert.False(await CreateControl().VerifyAndConsumeBackupCodeAsync(userId, "NOTAREALCODE99"));
    }

    [Fact]
    public async Task ResetPasswordWithBackupCodeAsync_ValidCode_ResetsPasswordAndConsumesCode()
    {
        var userId = SeedUserWithPassword();
        var codes = await CreateControl().GenerateBackupCodesAsync(userId);

        var outcome = await CreateControl().ResetPasswordWithBackupCodeAsync(Email, codes[0], "Brand-New-Password-9!");

        Assert.Equal(PasswordResetOutcome.Success, outcome);
        Assert.True(BCrypt.Net.BCrypt.Verify("Brand-New-Password-9!", _credentials.Get(userId)!.PasswordHash));
        // Code is consumed, so it can't be replayed.
        Assert.False(await CreateControl().VerifyAndConsumeBackupCodeAsync(userId, codes[0]));
    }

    // ---- rate limiting (NFSR-6.1) ----

    [Fact]
    public async Task InitiatePasswordResetAsync_FourthSelfServiceRequestInWindow_IsRateLimited()
    {
        SeedUserWithPassword();
        var control = CreateControl();

        Assert.True(await control.InitiatePasswordResetAsync(Email));
        Assert.True(await control.InitiatePasswordResetAsync(Email));
        Assert.True(await control.InitiatePasswordResetAsync(Email));
        // 4th within the hour exceeds the 3/hour cap.
        Assert.False(await control.InitiatePasswordResetAsync(Email));
    }

    [Fact]
    public async Task InitiatePasswordResetAsync_UnknownEmail_ReturnsTrueWithoutIssuingCode()
    {
        // Enumeration protection: no account still returns true and issues nothing.
        var result = await CreateControl().InitiatePasswordResetAsync("nobody@aegis.local");

        Assert.True(result);
        Assert.Empty(_recovery.Store);
    }
}
