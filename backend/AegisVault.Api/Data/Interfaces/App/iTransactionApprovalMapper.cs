namespace AegisVault.Api.Data.Interfaces.App;

using AegisVault.Api.Domain.Entities.App;

public interface iTransactionApprovalMapper
{
    Task InsertApprovalAsync(TransactionApproval approval, CancellationToken cancellationToken);
}
