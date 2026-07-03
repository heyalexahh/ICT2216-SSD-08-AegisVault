using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Domain.Controls;

public class BlockExplorerImportControl
{
    private const string DefaultProvider = "Etherscan";

    private readonly IBlockExplorerImportMapper blockExplorerImportMapper;
    private readonly IWalletProfileMapper walletProfileMapper;

    public BlockExplorerImportControl(
        IBlockExplorerImportMapper blockExplorerImportMapper,
        IWalletProfileMapper walletProfileMapper)
    {
        this.blockExplorerImportMapper = blockExplorerImportMapper;
        this.walletProfileMapper = walletProfileMapper;
    }

    public async Task<ImportBatchResponse> CreateImportBatchAsync(
        Guid walletProfileId,
        CreateImportBatchRequest request,
        CancellationToken cancellationToken)
    {
        var wallet = await walletProfileMapper.GetByIdAsync(walletProfileId, cancellationToken)
            ?? throw new KeyNotFoundException("Wallet profile not found.");

        var now = DateTimeOffset.UtcNow;
        var batch = new BlockExplorerImport
        {
            ImportBatchId = Guid.NewGuid(),
            WalletProfileId = wallet.WalletProfileId,
            InitiatedByUserId = wallet.UserId,
            ProviderName = string.IsNullOrWhiteSpace(request.ProviderName) ? DefaultProvider : request.ProviderName.Trim(),
            ImportStatus = ImportStatus.PENDING,
            ImportedCount = 0,
            StartedAt = now,
        };

        // NOTE: The batch is recorded as PENDING. Fetching history from the block explorer
        // (Etherscan V2, chainid per network, key from ETHERSCAN_API_KEY) and persisting the
        // returned rows into transaction_records is a follow-up. That step also needs a
        // transaction_records.recipient_address column to store the counterparty
        
        await blockExplorerImportMapper.AddAsync(batch, cancellationToken);
        await blockExplorerImportMapper.SaveChangesAsync(cancellationToken);
        return ToResponse(batch);
    }

    public async Task<IReadOnlyList<ImportBatchResponse>> GetImportBatchesAsync(Guid walletProfileId, CancellationToken cancellationToken)
    {
        _ = await walletProfileMapper.GetByIdAsync(walletProfileId, cancellationToken)
            ?? throw new KeyNotFoundException("Wallet profile not found.");

        var batches = await blockExplorerImportMapper.GetByWalletProfileIdAsync(walletProfileId, cancellationToken);
        return batches.Select(ToResponse).ToList();
    }

    private static ImportBatchResponse ToResponse(BlockExplorerImport batch)
    {
        return new ImportBatchResponse(
            batch.ImportBatchId,
            batch.WalletProfileId,
            batch.InitiatedByUserId,
            batch.ProviderName,
            batch.ImportStatus,
            batch.ImportedCount,
            batch.StartedAt,
            batch.CompletedAt);
    }
}

public sealed record CreateImportBatchRequest(string? ProviderName);

public sealed record ImportBatchResponse(
    Guid ImportBatchId,
    Guid WalletProfileId,
    Guid InitiatedByUserId,
    string? ProviderName,
    ImportStatus ImportStatus,
    int ImportedCount,
    DateTimeOffset StartedAt,
    DateTimeOffset? CompletedAt);