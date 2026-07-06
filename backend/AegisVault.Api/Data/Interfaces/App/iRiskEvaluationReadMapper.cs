using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Data.Interfaces.App;

public interface iRiskEvaluationReadMapper
{
    Task<RiskEvaluation?> FindCurrentByTransactionIdAsync(Guid transactionId, CancellationToken cancellationToken);
    Task<IReadOnlyDictionary<Guid, RiskEvaluation>> FindCurrentByTransactionIdsAsync(
        IReadOnlyCollection<Guid> transactionIds,
        CancellationToken cancellationToken);
}
