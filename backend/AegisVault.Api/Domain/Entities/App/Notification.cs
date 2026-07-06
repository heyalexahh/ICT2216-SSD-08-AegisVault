namespace AegisVault.Api.Domain.Entities.App;

public class Notification
{
    public Guid NotificationId { get; set; }
    public Guid UserId { get; set; }
    public Guid? RelatedTransactionId { get; set; }
    public Guid? RelatedWalletProfileId { get; set; }
    public NotificationEventType EventType { get; set; }
    public NotificationChannel Channel { get; set; }
    public string? Title { get; set; }
    public string? MaskedMessage { get; set; }
    public DeliveryStatus DeliveryStatus { get; set; }
    public int RetryCount { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? SentAt { get; set; }
    public DateTimeOffset? FailedAt { get; set; }
    public DateTimeOffset? ReadAt { get; set; }

    public UserAccount? User { get; set; }
    public TransactionRecord? RelatedTransaction { get; set; }
    public WalletProfile? RelatedWalletProfile { get; set; }
}
