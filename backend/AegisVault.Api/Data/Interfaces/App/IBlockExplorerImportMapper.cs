using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Data.Interfaces.App;

public interface IBlockExplorerImportMapper
{
    Task AddAsync(BlockExplorerImport import, CancellationToken cancellationToken);
    Task<IReadOnlyList<BlockExplorerImport>> GetByWalletProfileIdAsync(Guid walletProfileId, CancellationToken cancellationToken);
    Task<IReadOnlyList<string>> GetExistingTransactionHashesAsync(IReadOnlyCollection<string> hashes, CancellationToken cancellationToken);
    Task AddTransactionsAsync(IEnumerable<TransactionRecord> transactions, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}