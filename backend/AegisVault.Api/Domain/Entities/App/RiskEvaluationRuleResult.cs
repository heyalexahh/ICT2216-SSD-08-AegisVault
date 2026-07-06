namespace AegisVault.Api.Domain.Entities.App;

public class RiskEvaluationRuleResult
{
    public Guid RuleResultId { get; set; }
    public Guid RiskEvaluationId { get; set; }
    public Guid RiskRuleId { get; set; }
    public bool Matched { get; set; }
    public decimal? ScoreContribution { get; set; }
    public string? Reason { get; set; }

    public RiskEvaluation? RiskEvaluation { get; set; }
    public RiskRuleDefinition? RiskRule { get; set; }
}
