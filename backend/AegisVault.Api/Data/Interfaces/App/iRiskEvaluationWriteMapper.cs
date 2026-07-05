using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Data.Interfaces.App;

public interface iRiskEvaluationWriteMapper
{
    Task InsertRiskEvaluationAsync(RiskEvaluation evaluation, CancellationToken cancellationToken);
}
