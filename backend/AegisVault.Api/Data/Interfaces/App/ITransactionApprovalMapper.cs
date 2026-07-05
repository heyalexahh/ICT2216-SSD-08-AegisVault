namespace AegisVault.Api.Data.Interfaces.App;

using AegisVault.Api.Domain.Entities.App;

public interface ITransactionApprovalMapper
{
    Task InsertApprovalAsync(TransactionApproval approval, CancellationToken cancellationToken);
}
