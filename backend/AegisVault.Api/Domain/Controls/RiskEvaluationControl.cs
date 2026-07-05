using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Domain.Controls;

public class RiskEvaluationControl
{
    public Task<RiskEvaluation> CreateRiskEvaluationAsync(
        TransactionRecord transaction,
        Guid userId,
        CancellationToken cancellationToken)
    {
        var riskLevel = transaction.Amount switch
        {
            >= 10_000 => RiskLevel.HIGH,
            >= 1_000 => RiskLevel.MEDIUM,
            _ => RiskLevel.LOW
        };

        var evaluation = new RiskEvaluation
        {
            RiskEvaluationId = Guid.NewGuid(),
            TransactionId = transaction.TransactionId,
            RiskLevel = riskLevel,
            RiskScore = riskLevel switch
            {
                RiskLevel.HIGH => 85,
                RiskLevel.MEDIUM => 55,
                _ => 15
            },
            RuleVersion = "dev-local",
            ReasonSummary = "Local risk evaluation placeholder.",
            IsCurrent = true,
            EvaluatedAt = DateTimeOffset.UtcNow
        };

        return Task.FromResult(evaluation);
    }
}
