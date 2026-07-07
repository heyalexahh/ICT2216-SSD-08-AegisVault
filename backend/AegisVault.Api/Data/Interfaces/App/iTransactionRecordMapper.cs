using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Data.Interfaces.App;

public interface iTransactionRecordMapper
{
    Task InsertTransactionRecordAsync(TransactionRecord record, CancellationToken cancellationToken);
    Task<bool> TransactionHashExistsAsync(string transactionHash, CancellationToken cancellationToken);
    Task<TransactionRecord?> FindTransactionByIdAsync(Guid transactionId, CancellationToken cancellationToken);
    Task<IReadOnlyList<TransactionRecord>> FindTransactionsByUserIdAsync(Guid userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<TransactionRecord>> FindTransactionsByWalletProfileIdAsync(Guid walletProfileId, CancellationToken cancellationToken);
    Task UpdateTransactionStatusAsync(Guid transactionId, TransactionStatus status, CancellationToken cancellationToken);
    Task<int> CountRecentHighValueAsync(Guid userId, decimal minAmount, DateTimeOffset since, CancellationToken ct);
}
