namespace AegisVault.Api.Domain.Entities.App;

public class TrustedRecipient
{
    public Guid TrustedRecipientId { get; set; }
    public Guid UserId { get; set; }
    public string RecipientLabel { get; set; } = string.Empty;
    public string RecipientAddress { get; set; } = string.Empty;
    public NetworkType NetworkType { get; set; }
    public string? Remarks { get; set; }
    public RecipientStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? RemovedAt { get; set; }

    public UserAccount? User { get; set; }
}
