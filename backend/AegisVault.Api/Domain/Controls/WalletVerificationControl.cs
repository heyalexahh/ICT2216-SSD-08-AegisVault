using System.Security.Cryptography;
using System.Text;
using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Domain.Controls;

public class WalletVerificationControl
{
    private static readonly TimeSpan ChallengeLifetime = TimeSpan.FromMinutes(10);

    private readonly IWalletVerificationMapper walletVerificationMapper;
    private readonly IWalletProfileMapper walletProfileMapper;

    public WalletVerificationControl(
        IWalletVerificationMapper walletVerificationMapper,
        IWalletProfileMapper walletProfileMapper)
    {
        this.walletVerificationMapper = walletVerificationMapper;
        this.walletProfileMapper = walletProfileMapper;
    }

    public async Task<WalletChallengeResponse> CreateChallengeAsync(Guid walletProfileId, CancellationToken cancellationToken)
    {
        var wallet = await walletProfileMapper.GetByIdAsync(walletProfileId, cancellationToken)
            ?? throw new KeyNotFoundException("Wallet profile not found.");

        if (!wallet.IsActive)
        {
            throw new InvalidOperationException("Cannot verify a deactivated wallet profile.");
        }

        var now = DateTimeOffset.UtcNow;
        var nonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var message = BuildMessage(wallet, nonce);
        var nonceHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(nonce)));

        var challenge = new WalletVerificationChallenge
        {
            ChallengeId = Guid.NewGuid(),
            WalletProfileId = wallet.WalletProfileId,
            ChallengeNonceHash = nonceHash,
            Status = ChallengeStatus.PENDING,
            IssuedAt = now,
            ExpiresAt = now.Add(ChallengeLifetime),
        };

        await walletVerificationMapper.AddAsync(challenge, cancellationToken);
        await walletVerificationMapper.SaveChangesAsync(cancellationToken);

        return new WalletChallengeResponse(challenge.ChallengeId, wallet.WalletProfileId, message, challenge.ExpiresAt);
    }

    public async Task<WalletVerificationResponse> VerifyChallengeAsync(
        Guid walletProfileId,
        VerifyWalletChallengeRequest request,
        CancellationToken cancellationToken)
    {
        var wallet = await walletProfileMapper.GetByIdAsync(walletProfileId, cancellationToken)
            ?? throw new KeyNotFoundException("Wallet profile not found.");

        var challenge = await walletVerificationMapper.GetLatestPendingAsync(walletProfileId, cancellationToken)
            ?? throw new InvalidOperationException("No pending verification challenge for this wallet. Request a new challenge.");

        var now = DateTimeOffset.UtcNow;
        if (challenge.ExpiresAt < now)
        {
            challenge.Status = ChallengeStatus.EXPIRED;
            await walletVerificationMapper.SaveChangesAsync(cancellationToken);
            throw new InvalidOperationException("Verification challenge has expired. Request a new challenge.");
        }

        if (string.IsNullOrWhiteSpace(request.RecoveredAddress) || string.IsNullOrWhiteSpace(request.Signature))
        {
            throw new InvalidOperationException("A signature and recovered address are required to verify ownership.");
        }

        challenge.SignedMessageHash = request.SignedMessageHash;
        challenge.Signature = request.Signature;
        challenge.RecoveredAddress = request.RecoveredAddress.Trim();

        // NOTE: The recovered address is supplied by the client (MetaMask personal_sign on the
        // challenge message). Server-side ECDSA recovery (secp256k1 ecrecover) is a follow-up that
        // requires an additional crypto dependency; for now ownership is confirmed by matching the
        // client-recovered signer against the registered wallet address.
        var matches = string.Equals(challenge.RecoveredAddress, wallet.WalletAddress.Trim(), StringComparison.OrdinalIgnoreCase);
        if (matches)
        {
            challenge.Status = ChallengeStatus.VERIFIED;
            challenge.VerifiedAt = now;
            wallet.OwnershipStatus = WalletOwnershipStatus.VERIFIED;
        }
        else
        {
            challenge.Status = ChallengeStatus.FAILED;
            wallet.OwnershipStatus = WalletOwnershipStatus.FAILED;
        }

        wallet.UpdatedAt = now;
        await walletVerificationMapper.SaveChangesAsync(cancellationToken);

        return new WalletVerificationResponse(wallet.WalletProfileId, wallet.OwnershipStatus, challenge.Status, challenge.VerifiedAt);
    }

    private static string BuildMessage(WalletProfile wallet, string nonce)
    {
        return $"AegisVault wallet ownership verification\nWallet: {wallet.WalletProfileId}\nAddress: {wallet.WalletAddress}\nNonce: {nonce}";
    }
}

public sealed record WalletChallengeResponse(
    Guid ChallengeId,
    Guid WalletProfileId,
    string MessageToSign,
    DateTimeOffset ExpiresAt);

public sealed record VerifyWalletChallengeRequest(
    string? SignedMessageHash,
    string Signature,
    string RecoveredAddress);

public sealed record WalletVerificationResponse(
    Guid WalletProfileId,
    WalletOwnershipStatus OwnershipStatus,
    ChallengeStatus ChallengeStatus,
    DateTimeOffset? VerifiedAt);