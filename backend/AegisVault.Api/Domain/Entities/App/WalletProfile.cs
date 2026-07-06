namespace AegisVault.Api.Domain.Entities.App;

public class WalletProfile
{
    public Guid WalletProfileId { get; set; }
    public Guid UserId { get; set; }
    public string WalletLabel { get; set; } = string.Empty;
    public string WalletAddress { get; set; } = string.Empty;
    public NetworkType NetworkType { get; set; }
    public string? Metadata { get; set; }
    public WalletOwnershipStatus OwnershipStatus { get; set; }
    public bool IsActive { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? DeactivatedAt { get; set; }

    public UserAccount? User { get; set; }
    public ICollection<WalletVerificationChallenge> VerificationChallenges { get; set; } = new List<WalletVerificationChallenge>();
    public ICollection<BlockExplorerImport> BlockExplorerImports { get; set; } = new List<BlockExplorerImport>();
    public ICollection<TransactionRecord> TransactionRecords { get; set; } = new List<TransactionRecord>();
    public ICollection<Notification> Notifications { get; set; } = new List<Notification>();
}
