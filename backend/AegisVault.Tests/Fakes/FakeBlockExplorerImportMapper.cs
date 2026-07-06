using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Tests.Fakes;

// In-memory iBlockExplorerImportMapper. ExistingHashes lets a test simulate transactions
// already stored so de-duplication (SFR-4.9) can be asserted.
public class FakeBlockExplorerImportMapper : iBlockExplorerImportMapper
{
    public List<BlockExplorerImport> Batches { get; } = new();
    public List<TransactionRecord> Transactions { get; } = new();
    public HashSet<string> ExistingHashes { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Task AddAsync(BlockExplorerImport import, CancellationToken cancellationToken)
    {
        Batches.Add(import);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<BlockExplorerImport>> GetByWalletProfileIdAsync(Guid walletProfileId, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<BlockExplorerImport>>(Batches.Where(b => b.WalletProfileId == walletProfileId).ToList());

    public Task<IReadOnlyList<string>> GetExistingTransactionHashesAsync(IReadOnlyCollection<string> hashes, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<string>>(hashes.Where(ExistingHashes.Contains).ToList());

    public Task AddTransactionsAsync(IEnumerable<TransactionRecord> transactions, CancellationToken cancellationToken)
    {
        Transactions.AddRange(transactions);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
