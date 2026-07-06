namespace AegisVault.Api.Domain.Entities.App;

public class TransactionRecord
{
    public Guid TransactionId { get; set; }
    public Guid WalletProfileId { get; set; }
    public Guid SubmittedByUserId { get; set; }
    public Guid? ImportBatchId { get; set; }
    public decimal Amount { get; set; }
    public NetworkType NetworkType { get; set; }
    public string? TransactionHash { get; set; }
    public string? RecipientAddress { get; set; }
    public DateTimeOffset? TransactionTimestamp { get; set; }
    public TransactionSourceType SourceType { get; set; }
    public TransactionStatus TransactionStatus { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public WalletProfile? WalletProfile { get; set; }
    public UserAccount? SubmittedByUser { get; set; }
    public BlockExplorerImport? ImportBatch { get; set; }
    public ICollection<RiskEvaluation> RiskEvaluations { get; set; } = new List<RiskEvaluation>();
    public ICollection<ReauthenticationChallenge> ReauthenticationChallenges { get; set; } = new List<ReauthenticationChallenge>();
    public ICollection<TransactionApproval> TransactionApprovals { get; set; } = new List<TransactionApproval>();
    public ICollection<Notification> Notifications { get; set; } = new List<Notification>();
}
