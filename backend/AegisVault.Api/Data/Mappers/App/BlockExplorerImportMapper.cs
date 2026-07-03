using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Data.UnitOfWork;
using AegisVault.Api.Domain.Entities.App;
using Microsoft.EntityFrameworkCore;

namespace AegisVault.Api.Data.Mappers.App;

public class BlockExplorerImportMapper : IBlockExplorerImportMapper
{
    private readonly AppDbContext db;

    public BlockExplorerImportMapper(AppDbContext db)
    {
        this.db = db;
    }

    public Task AddAsync(BlockExplorerImport import, CancellationToken cancellationToken)
    {
        db.BlockExplorerImports.Add(import);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<BlockExplorerImport>> GetByWalletProfileIdAsync(Guid walletProfileId, CancellationToken cancellationToken)
    {
        return await db.BlockExplorerImports
            .AsNoTracking()
            .Where(import => import.WalletProfileId == walletProfileId)
            .OrderByDescending(import => import.StartedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<string>> GetExistingTransactionHashesAsync(IReadOnlyCollection<string> hashes, CancellationToken cancellationToken)
    {
        if (hashes.Count == 0)
        {
            return Array.Empty<string>();
        }

        return await db.TransactionRecords
            .AsNoTracking()
            .Where(transaction => transaction.TransactionHash != null && hashes.Contains(transaction.TransactionHash))
            .Select(transaction => transaction.TransactionHash!)
            .ToListAsync(cancellationToken);
    }

    public Task AddTransactionsAsync(IEnumerable<TransactionRecord> transactions, CancellationToken cancellationToken)
    {
        db.TransactionRecords.AddRange(transactions);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        return db.SaveChangesAsync(cancellationToken);
    }
}