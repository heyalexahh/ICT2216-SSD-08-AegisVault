using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Data.UnitOfWork;
using AegisVault.Api.Domain.Entities.App;
using Microsoft.EntityFrameworkCore;

namespace AegisVault.Api.Data.Mappers.App;

public class RiskEvaluationMapper : iRiskEvaluationReadMapper, iRiskEvaluationWriteMapper
{
    private readonly AppDbContext db;

    public RiskEvaluationMapper(AppDbContext db)
    {
        this.db = db;
    }

    public async Task InsertRiskEvaluationAsync(RiskEvaluation evaluation, CancellationToken cancellationToken)
    {
        await db.RiskEvaluations.AddAsync(evaluation, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task<RiskEvaluation?> FindCurrentByTransactionIdAsync(Guid transactionId, CancellationToken cancellationToken)
    {
        return db.RiskEvaluations
            .AsNoTracking()
            .Where(evaluation => evaluation.TransactionId == transactionId && evaluation.IsCurrent)
            .OrderByDescending(evaluation => evaluation.EvaluatedAt)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, RiskEvaluation>> FindCurrentByTransactionIdsAsync(
        IReadOnlyCollection<Guid> transactionIds,
        CancellationToken cancellationToken)
    {
        if (transactionIds.Count == 0)
        {
            return new Dictionary<Guid, RiskEvaluation>();
        }

        var evaluations = await db.RiskEvaluations
            .AsNoTracking()
            .Where(evaluation => transactionIds.Contains(evaluation.TransactionId) && evaluation.IsCurrent)
            .OrderByDescending(evaluation => evaluation.EvaluatedAt)
            .ToListAsync(cancellationToken);

        return evaluations
            .GroupBy(evaluation => evaluation.TransactionId)
            .ToDictionary(group => group.Key, group => group.First());
    }
}
