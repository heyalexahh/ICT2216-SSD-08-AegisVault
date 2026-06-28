namespace AegisVault.Api.Domain.Entities.App;

public class ReauthenticationChallenge
{
    public Guid ReauthChallengeId { get; set; }
    public Guid UserId { get; set; }
    public Guid? TransactionId { get; set; }
    public string ChallengeTokenHash { get; set; } = string.Empty;
    public ReauthPurpose Purpose { get; set; }
    public ChallengeStatus Status { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? ConsumedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public UserAccount? User { get; set; }
    public TransactionRecord? Transaction { get; set; }
    public ICollection<TransactionApproval> TransactionApprovals { get; set; } = new List<TransactionApproval>();
}
