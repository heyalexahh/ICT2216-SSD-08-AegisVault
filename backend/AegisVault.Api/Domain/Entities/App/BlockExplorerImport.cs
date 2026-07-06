namespace AegisVault.Api.Domain.Entities.App;

public class BlockExplorerImport
{
    public Guid ImportBatchId { get; set; }
    public Guid WalletProfileId { get; set; }
    public Guid InitiatedByUserId { get; set; }
    public string? ProviderName { get; set; }
    public ImportStatus ImportStatus { get; set; }
    public int ImportedCount { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }

    public WalletProfile? WalletProfile { get; set; }
    public UserAccount? InitiatedByUser { get; set; }
    public ICollection<TransactionRecord> TransactionRecords { get; set; } = new List<TransactionRecord>();
}
