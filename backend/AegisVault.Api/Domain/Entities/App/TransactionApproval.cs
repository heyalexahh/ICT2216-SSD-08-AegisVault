namespace AegisVault.Api.Domain.Entities.App;

public class TransactionApproval
{
    public Guid ApprovalId { get; set; }
    public Guid TransactionId { get; set; }
    public Guid ApprovedByUserId { get; set; }
    public Guid? ReauthChallengeId { get; set; }
    public ApprovalStatus ApprovalStatus { get; set; }
    public string? ApprovalSignatureHash { get; set; }
    public DateTimeOffset? ApprovedAt { get; set; }
    public DateTimeOffset? ExpiresAt { get; set; }
    public string? Remarks { get; set; }

    public TransactionRecord? Transaction { get; set; }
    public UserAccount? ApprovedByUser { get; set; }
    public ReauthenticationChallenge? ReauthChallenge { get; set; }
}
