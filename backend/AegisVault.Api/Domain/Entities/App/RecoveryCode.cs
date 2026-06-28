namespace AegisVault.Api.Domain.Entities.App;

public class RecoveryCode
{
    public Guid RecoveryCodeId { get; set; }
    public Guid UserId { get; set; }
    public RecoveryCodeType CodeType { get; set; }
    public string CodeHash { get; set; } = string.Empty;
    public DateTimeOffset? ExpiresAt { get; set; }
    public DateTimeOffset? ConsumedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public UserAccount? User { get; set; }
}
