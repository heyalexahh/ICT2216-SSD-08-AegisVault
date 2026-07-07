using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Data.UnitOfWork;
using AegisVault.Api.Domain.Entities.App;
using Microsoft.EntityFrameworkCore;

namespace AegisVault.Api.Data.Mappers.App;

public class TransactionRecordMapper : iTransactionRecordMapper
{
    private readonly AppDbContext context;

    public TransactionRecordMapper(AppDbContext context)
    {
        this.context = context;
    }

    public async Task InsertTransactionRecordAsync(TransactionRecord record, CancellationToken cancellationToken)
    {
        await context.TransactionRecords.AddAsync(record, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
    }

    public Task<bool> TransactionHashExistsAsync(string transactionHash, CancellationToken cancellationToken) =>
        context.TransactionRecords.AnyAsync(t => t.TransactionHash == transactionHash, cancellationToken);

    public Task<TransactionRecord?> FindTransactionByIdAsync(Guid transactionId, CancellationToken cancellationToken) =>
        context.TransactionRecords.FirstOrDefaultAsync(t => t.TransactionId == transactionId, cancellationToken);

    public async Task<IReadOnlyList<TransactionRecord>> FindTransactionsByUserIdAsync(Guid userId, CancellationToken cancellationToken) =>
        await context.TransactionRecords
            .Where(t => t.SubmittedByUserId == userId)
            .OrderByDescending(t => t.TransactionTimestamp)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<TransactionRecord>> FindTransactionsByWalletProfileIdAsync(Guid walletProfileId, CancellationToken cancellationToken) =>
        await context.TransactionRecords
            .Where(t => t.WalletProfileId == walletProfileId)
            .OrderByDescending(t => t.TransactionTimestamp)
            .ToListAsync(cancellationToken);

    public async Task UpdateTransactionStatusAsync(Guid transactionId, TransactionStatus status, CancellationToken cancellationToken)
    {
        var record = await context.TransactionRecords.FirstOrDefaultAsync(t => t.TransactionId == transactionId, cancellationToken)
            ?? throw new KeyNotFoundException($"Transaction {transactionId} not found.");

        record.TransactionStatus = status;
        record.UpdatedAt = DateTimeOffset.UtcNow;
        await context.SaveChangesAsync(cancellationToken);
    }

    public Task<int> CountRecentHighValueAsync(Guid userId, decimal minAmount, DateTimeOffset since, CancellationToken ct)
    => context.TransactionRecords
        .AsNoTracking()
        .CountAsync(t => t.SubmittedByUserId == userId
                      && t.Amount >= minAmount
                      && t.CreatedAt >= since, ct);
}
