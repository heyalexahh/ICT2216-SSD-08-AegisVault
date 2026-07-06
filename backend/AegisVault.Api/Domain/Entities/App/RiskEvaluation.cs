namespace AegisVault.Api.Domain.Entities.App;

public class RiskEvaluation
{
    public Guid RiskEvaluationId { get; set; }
    public Guid TransactionId { get; set; }
    public RiskLevel RiskLevel { get; set; }
    public decimal? RiskScore { get; set; }
    public string? RuleVersion { get; set; }
    public string? ReasonSummary { get; set; }
    public string? ThresholdSnapshot { get; set; }
    public bool IsCurrent { get; set; }
    public DateTimeOffset EvaluatedAt { get; set; }

    public TransactionRecord? Transaction { get; set; }
    public ICollection<RiskEvaluationRuleResult> RuleResults { get; set; } = new List<RiskEvaluationRuleResult>();
}
