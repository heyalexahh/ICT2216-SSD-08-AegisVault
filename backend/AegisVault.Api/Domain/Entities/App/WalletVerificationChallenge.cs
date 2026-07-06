namespace AegisVault.Api.Domain.Entities.App;

public class WalletVerificationChallenge
{
    public Guid ChallengeId { get; set; }
    public Guid WalletProfileId { get; set; }
    public string ChallengeNonceHash { get; set; } = string.Empty;
    public string? SignedMessageHash { get; set; }
    public string? Signature { get; set; }
    public string? RecoveredAddress { get; set; }
    public ChallengeStatus Status { get; set; }
    public DateTimeOffset IssuedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? VerifiedAt { get; set; }

    public WalletProfile? WalletProfile { get; set; }
}
