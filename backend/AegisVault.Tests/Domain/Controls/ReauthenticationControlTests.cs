using AegisVault.Api.Domain.Entities.App;
using AegisVault.Api.Services.App;
using AegisVault.Tests.Fakes;
using Xunit;

namespace AegisVault.Tests.Domain.Controls;

// FR-4.4 re-auth challenge lifecycle. SFR-4.6 / NFSR-3.3: 5-minute expiry and single-use semantics.
// SFR-1.7: token comparison is constant-time (behaviourally, a wrong token fails the challenge).
public class ReauthenticationControlTests
{
    private readonly FakeReauthenticationChallengesMapper _challenges = new();

    private ReauthenticationControl CreateControl() => new(_challenges);

    [Fact]
    public async Task InitiateChallengeAsync_CreatesPendingChallengeWithFiveMinuteExpiry()
    {
        var userId = Guid.NewGuid();
        var txId = Guid.NewGuid();

        var challenge = await CreateControl().InitiateChallengeAsync(userId, ReauthPurpose.HIGH_RISK_TRANSACTION_APPROVAL, txId);

        var stored = Assert.Single(_challenges.Store);
        Assert.Equal(ChallengeStatus.PENDING, stored.Status);
        Assert.Equal(txId, stored.TransactionId);
        // ~5 minute window (NFSR-3.3); allow slack for execution time.
        var window = stored.ExpiresAt - stored.CreatedAt;
        Assert.InRange(window.TotalMinutes, 4.5, 5.5);
        // The raw token is handed back to the caller but never stored in plaintext.
        Assert.NotEqual(stored.ChallengeTokenHash, challenge.ChallengeTokenHash);
    }

    [Fact]
    public async Task VerifyAndConsumeChallengeAsync_CorrectToken_VerifiesAndConsumes()
    {
        var control = CreateControl();
        var challenge = await control.InitiateChallengeAsync(Guid.NewGuid(), ReauthPurpose.HIGH_RISK_TRANSACTION_APPROVAL);
        var rawToken = challenge.ChallengeTokenHash; // control returns the raw token in this field

        var result = await control.VerifyAndConsumeChallengeAsync(challenge.ReauthChallengeId, rawToken);

        Assert.True(result);
        Assert.Equal(ChallengeStatus.VERIFIED, _challenges.Store.Single().Status);
    }

    [Fact]
    public async Task VerifyAndConsumeChallengeAsync_IsSingleUse_SecondAttemptFails()
    {
        var control = CreateControl();
        var challenge = await control.InitiateChallengeAsync(Guid.NewGuid(), ReauthPurpose.HIGH_RISK_TRANSACTION_APPROVAL);
        var rawToken = challenge.ChallengeTokenHash;

        Assert.True(await control.VerifyAndConsumeChallengeAsync(challenge.ReauthChallengeId, rawToken));
        // Already VERIFIED (consumed) — replay must be rejected (SFR-4.6).
        Assert.False(await control.VerifyAndConsumeChallengeAsync(challenge.ReauthChallengeId, rawToken));
    }

    [Fact]
    public async Task VerifyAndConsumeChallengeAsync_WrongToken_FailsAndMarksFailed()
    {
        var control = CreateControl();
        var challenge = await control.InitiateChallengeAsync(Guid.NewGuid(), ReauthPurpose.HIGH_RISK_TRANSACTION_APPROVAL);

        var result = await control.VerifyAndConsumeChallengeAsync(challenge.ReauthChallengeId, "wrong-token");

        Assert.False(result);
        Assert.Equal(ChallengeStatus.FAILED, _challenges.Store.Single().Status);
    }

    [Fact]
    public async Task VerifyAndConsumeChallengeAsync_ExpiredChallenge_FailsAndMarksExpired()
    {
        // Seed a challenge that is already past its expiry.
        var challenge = new ReauthenticationChallenge
        {
            ReauthChallengeId = Guid.NewGuid(),
            UserId = Guid.NewGuid(),
            ChallengeTokenHash = "irrelevant",
            Purpose = ReauthPurpose.HIGH_RISK_TRANSACTION_APPROVAL,
            Status = ChallengeStatus.PENDING,
            CreatedAt = DateTimeOffset.UtcNow.AddMinutes(-10),
            ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(-5),
        };
        _challenges.Store.Add(challenge);

        var result = await CreateControl().VerifyAndConsumeChallengeAsync(challenge.ReauthChallengeId, "anything");

        Assert.False(result);
        Assert.Equal(ChallengeStatus.EXPIRED, challenge.Status);
    }

    [Fact]
    public async Task VerifyAndConsumeChallengeAsync_UnknownChallenge_ReturnsFalse()
    {
        var result = await CreateControl().VerifyAndConsumeChallengeAsync(Guid.NewGuid(), "token");

        Assert.False(result);
    }
}
