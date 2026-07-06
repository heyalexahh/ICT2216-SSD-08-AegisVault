using System.Security.Cryptography;
using System.Text;
using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.Audit;
using AegisVault.Api.Domain.Entities.App;
using Nethereum.Signer;

namespace AegisVault.Api.Domain.Controls;

public class WalletVerificationControl
{
    private static readonly TimeSpan ChallengeLifetime = TimeSpan.FromMinutes(10);
    private static readonly EthereumMessageSigner MessageSigner = new();

    private readonly IWalletVerificationMapper walletVerificationMapper;
    private readonly IWalletProfileMapper walletProfileMapper;
    private readonly AuditLogControl? auditLogControl;

    public WalletVerificationControl(
        IWalletVerificationMapper walletVerificationMapper,
        IWalletProfileMapper walletProfileMapper,
        AuditLogControl? auditLogControl = null)
    {
        this.walletVerificationMapper = walletVerificationMapper;
        this.walletProfileMapper = walletProfileMapper;
        this.auditLogControl = auditLogControl;
    }

    public async Task<WalletChallengeResponse> CreateChallengeAsync(Guid userId, Guid walletProfileId, CancellationToken cancellationToken)
    {
        var wallet = await GetOwnedWalletOrThrowAsync(userId, walletProfileId, cancellationToken);

        if (!wallet.IsActive)
        {
            throw new InvalidOperationException("Cannot verify a deactivated wallet profile.");
        }

        var now = DateTimeOffset.UtcNow;

        // The challenge id is a random per-challenge value that is persisted, so the server can
        // rebuild the exact signed message at verify time and recover the signer from the signature.
        var challengeId = Guid.NewGuid();
        var message = BuildMessage(wallet, challengeId);
        var nonceHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(challengeId.ToString())));

        var challenge = new WalletVerificationChallenge
        {
            ChallengeId = challengeId,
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
        Guid userId,
        Guid walletProfileId,
        VerifyWalletChallengeRequest request,
        CancellationToken cancellationToken)
    {
        var wallet = await GetOwnedWalletOrThrowAsync(userId, walletProfileId, cancellationToken);

        var challenge = await walletVerificationMapper.GetLatestPendingAsync(walletProfileId, cancellationToken)
            ?? throw new InvalidOperationException("No pending verification challenge for this wallet. Request a new challenge.");

        var now = DateTimeOffset.UtcNow;
        if (challenge.ExpiresAt < now)
        {
            challenge.Status = ChallengeStatus.EXPIRED;
            await walletVerificationMapper.SaveChangesAsync(cancellationToken);
            throw new InvalidOperationException("Verification challenge has expired. Request a new challenge.");
        }

        if (string.IsNullOrWhiteSpace(request.Signature))
        {
            throw new InvalidOperationException("A wallet signature is required to verify ownership.");
        }

        // Rebuild the exact message we issued for this challenge and recover the signer from the
        // signature server-side (secp256k1 ecrecover over the EIP-191 personal_sign hash). The
        // recovered address is derived here, never trusted from the client.
        var message = BuildMessage(wallet, challenge.ChallengeId);
        var recoveredAddress = RecoverSigner(message, request.Signature);

        challenge.SignedMessageHash = request.SignedMessageHash;
        challenge.Signature = request.Signature;
        challenge.RecoveredAddress = recoveredAddress;

        var matches = recoveredAddress is not null
            && string.Equals(recoveredAddress, wallet.WalletAddress.Trim(), StringComparison.OrdinalIgnoreCase);
        if (matches)
        {
            challenge.Status = ChallengeStatus.VERIFIED;
            challenge.VerifiedAt = now;
            wallet.OwnershipStatus = WalletOwnershipStatus.VERIFIED;
            wallet.UpdatedAt = now;
        }
        else
        {
            // A bad/mismatched signature fails only this challenge row. The wallet's ownership
            // status is left untouched so it stays retryable — the user can request a fresh
            // challenge and verify again. One wrong signature (e.g. signing from the wrong
            // account) must not brand the wallet itself as FAILED.
            challenge.Status = ChallengeStatus.FAILED;
        }

        await walletVerificationMapper.SaveChangesAsync(cancellationToken);
        if (matches)
        {
            await auditLogControl.AppendSafeAsync(
                AuditEventType.WALLET_VERIFIED,
                AuditSeverity.LOW,
                "Wallet ownership verification completed.",
                userId,
                "USER",
                AuditTargetType.WALLET_PROFILE,
                wallet.WalletProfileId,
                new Dictionary<string, string?>
                {
                    ["challengeId"] = challenge.ChallengeId.ToString(),
                    ["walletAddressHash"] = AuditEventSafeAppender.Sha256Hex(wallet.WalletAddress),
                },
                cancellationToken);
        }

        return new WalletVerificationResponse(wallet.WalletProfileId, wallet.OwnershipStatus, challenge.Status, challenge.VerifiedAt);
    }

    private async Task<WalletProfile> GetOwnedWalletOrThrowAsync(Guid userId, Guid walletProfileId, CancellationToken cancellationToken)
    {
        var wallet = await walletProfileMapper.GetByIdAsync(walletProfileId, cancellationToken);
        if (wallet is null || wallet.UserId != userId)
        {
            throw new KeyNotFoundException("Wallet profile not found.");
        }

        return wallet;
    }

    private static string? RecoverSigner(string message, string signature)
    {
        try
        {
            return MessageSigner.EncodeUTF8AndEcRecover(message, signature);
        }
        catch
        {
            // Malformed signature -> treat as a failed verification rather than a server error.
            return null;
        }
    }

    private static string BuildMessage(WalletProfile wallet, Guid challengeId)
    {
        return $"AegisVault wallet ownership verification\nWallet: {wallet.WalletProfileId}\nAddress: {wallet.WalletAddress}\nChallenge: {challengeId}";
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
    string? RecoveredAddress);

public sealed record WalletVerificationResponse(
    Guid WalletProfileId,
    WalletOwnershipStatus OwnershipStatus,
    ChallengeStatus ChallengeStatus,
    DateTimeOffset? VerifiedAt);
