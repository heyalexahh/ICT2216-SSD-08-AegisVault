using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Data.UnitOfWork;
using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Data.Mappers.App;

public class TransactionApprovalMapper : ITransactionApprovalMapper
{
    private readonly AppDbContext db;

    public TransactionApprovalMapper(AppDbContext db)
    {
        this.db = db;
    }

    public async Task InsertApprovalAsync(TransactionApproval approval, CancellationToken cancellationToken)
    {
        await db.TransactionApprovals.AddAsync(approval, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }
}
