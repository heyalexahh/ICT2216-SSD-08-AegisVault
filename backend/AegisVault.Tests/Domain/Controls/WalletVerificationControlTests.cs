using AegisVault.Api.Domain.Controls;
using AegisVault.Api.Domain.Entities.App;
using AegisVault.Tests.Fakes;
using Nethereum.Signer;
using Xunit;

namespace AegisVault.Tests.Domain.Controls;

// FR-2.5: prove wallet ownership by signing a server challenge.
// SFR-2.3: single-use, unexpired nonce. SFR-2.4: signature must ecrecover to the registered address.
// SFR-2.5: verification is bound to the initiating account (owner-scoped lookups).
public class WalletVerificationControlTests
{
    private static readonly EthereumMessageSigner Signer = new();

    private readonly FakeWalletVerificationMapper _challenges = new();
    private readonly FakeWalletProfileMapper _wallets = new();

    private WalletVerificationControl CreateControl() => new(_challenges, _wallets);

    // Seeds a wallet whose address is the public address of a freshly generated Ethereum key,
    // so we can produce a real EIP-191 signature that ecrecovers to it.
    private (WalletProfile Wallet, EthECKey Key) SeedSignableWallet(Guid userId, bool isActive = true)
    {
        var key = EthECKey.GenerateKey();
        var wallet = new WalletProfile
        {
            WalletProfileId = Guid.NewGuid(),
            UserId = userId,
            WalletLabel = "Signable",
            WalletAddress = key.GetPublicAddress(),
            NetworkType = NetworkType.SEPOLIA,
            OwnershipStatus = WalletOwnershipStatus.UNVERIFIED,
            IsActive = isActive,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        };
        _wallets.Store.Add(wallet);
        return (wallet, key);
    }

    // ---- CreateChallengeAsync ----

    [Fact]
    public async Task CreateChallengeAsync_ActiveOwnedWallet_PersistsPendingChallenge()
    {
        var userId = Guid.NewGuid();
        var (wallet, _) = SeedSignableWallet(userId);

        var response = await CreateControl().CreateChallengeAsync(userId, wallet.WalletProfileId, CancellationToken.None);

        Assert.Contains(wallet.WalletAddress, response.MessageToSign);
        Assert.Contains(response.ChallengeId.ToString(), response.MessageToSign);
        var challenge = Assert.Single(_challenges.Store);
        Assert.Equal(ChallengeStatus.PENDING, challenge.Status);
        Assert.True(challenge.ExpiresAt > DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task CreateChallengeAsync_DeactivatedWallet_Throws()
    {
        var userId = Guid.NewGuid();
        var (wallet, _) = SeedSignableWallet(userId, isActive: false);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateControl().CreateChallengeAsync(userId, wallet.WalletProfileId, CancellationToken.None));
    }

    [Fact]
    public async Task CreateChallengeAsync_OtherUsersWallet_ThrowsNotFound()
    {
        var owner = Guid.NewGuid();
        var (wallet, _) = SeedSignableWallet(owner);

        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => CreateControl().CreateChallengeAsync(Guid.NewGuid(), wallet.WalletProfileId, CancellationToken.None));
    }

    // ---- VerifyChallengeAsync ----

    [Fact]
    public async Task VerifyChallengeAsync_SignatureFromRegisteredKey_MarksWalletVerified()
    {
        var userId = Guid.NewGuid();
        var (wallet, key) = SeedSignableWallet(userId);
        var control = CreateControl();

        var challenge = await control.CreateChallengeAsync(userId, wallet.WalletProfileId, CancellationToken.None);
        var signature = Signer.EncodeUTF8AndSign(challenge.MessageToSign, key);

        var result = await control.VerifyChallengeAsync(
            userId, wallet.WalletProfileId, new VerifyWalletChallengeRequest(null, signature, null), CancellationToken.None);

        Assert.Equal(WalletOwnershipStatus.VERIFIED, result.OwnershipStatus);
        Assert.Equal(ChallengeStatus.VERIFIED, result.ChallengeStatus);
        Assert.Equal(WalletOwnershipStatus.VERIFIED, _wallets.Store.Single().OwnershipStatus);
    }

    [Fact]
    public async Task VerifyChallengeAsync_SignatureFromDifferentKey_FailsAndWalletStaysUnverified()
    {
        var userId = Guid.NewGuid();
        var (wallet, _) = SeedSignableWallet(userId);
        var control = CreateControl();

        var challenge = await control.CreateChallengeAsync(userId, wallet.WalletProfileId, CancellationToken.None);
        // Sign with an unrelated key — ecrecover yields an address that is not the registered one.
        var wrongKey = EthECKey.GenerateKey();
        var signature = Signer.EncodeUTF8AndSign(challenge.MessageToSign, wrongKey);

        var result = await control.VerifyChallengeAsync(
            userId, wallet.WalletProfileId, new VerifyWalletChallengeRequest(null, signature, null), CancellationToken.None);

        Assert.Equal(ChallengeStatus.FAILED, result.ChallengeStatus);
        Assert.Equal(WalletOwnershipStatus.UNVERIFIED, _wallets.Store.Single().OwnershipStatus);
    }

    [Fact]
    public async Task VerifyChallengeAsync_MalformedSignature_FailsWithoutServerError()
    {
        var userId = Guid.NewGuid();
        var (wallet, _) = SeedSignableWallet(userId);
        var control = CreateControl();

        await control.CreateChallengeAsync(userId, wallet.WalletProfileId, CancellationToken.None);

        var result = await control.VerifyChallengeAsync(
            userId, wallet.WalletProfileId, new VerifyWalletChallengeRequest(null, "0xnotarealsignature", null), CancellationToken.None);

        Assert.Equal(ChallengeStatus.FAILED, result.ChallengeStatus);
        Assert.Equal(WalletOwnershipStatus.UNVERIFIED, _wallets.Store.Single().OwnershipStatus);
    }

    [Fact]
    public async Task VerifyChallengeAsync_ChallengeIsSingleUse_SecondAttemptHasNoPendingChallenge()
    {
        var userId = Guid.NewGuid();
        var (wallet, key) = SeedSignableWallet(userId);
        var control = CreateControl();

        var challenge = await control.CreateChallengeAsync(userId, wallet.WalletProfileId, CancellationToken.None);
        var signature = Signer.EncodeUTF8AndSign(challenge.MessageToSign, key);
        await control.VerifyChallengeAsync(userId, wallet.WalletProfileId, new VerifyWalletChallengeRequest(null, signature, null), CancellationToken.None);

        // The challenge is consumed (VERIFIED), so no PENDING challenge remains to replay.
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => control.VerifyChallengeAsync(userId, wallet.WalletProfileId, new VerifyWalletChallengeRequest(null, signature, null), CancellationToken.None));
    }

    [Fact]
    public async Task VerifyChallengeAsync_ExpiredChallenge_ThrowsAndMarksExpired()
    {
        var userId = Guid.NewGuid();
        var (wallet, _) = SeedSignableWallet(userId);
        var challenge = new WalletVerificationChallenge
        {
            ChallengeId = Guid.NewGuid(),
            WalletProfileId = wallet.WalletProfileId,
            ChallengeNonceHash = "hash",
            Status = ChallengeStatus.PENDING,
            IssuedAt = DateTimeOffset.UtcNow.AddMinutes(-20),
            ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(-10),
        };
        _challenges.Store.Add(challenge);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateControl().VerifyChallengeAsync(userId, wallet.WalletProfileId, new VerifyWalletChallengeRequest(null, "sig", null), CancellationToken.None));

        Assert.Equal(ChallengeStatus.EXPIRED, challenge.Status);
    }

    [Fact]
    public async Task VerifyChallengeAsync_OtherUsersWallet_ThrowsNotFound()
    {
        var owner = Guid.NewGuid();
        var (wallet, _) = SeedSignableWallet(owner);

        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => CreateControl().VerifyChallengeAsync(Guid.NewGuid(), wallet.WalletProfileId, new VerifyWalletChallengeRequest(null, "sig", null), CancellationToken.None));
    }
}
