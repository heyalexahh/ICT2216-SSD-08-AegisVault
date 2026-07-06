namespace AegisVault.Api.Domain.Entities.App;

public class RiskRuleDefinition
{
    public Guid RiskRuleId { get; set; }
    public string RuleCode { get; set; } = string.Empty;
    public string RuleName { get; set; } = string.Empty;
    public string? RuleDescription { get; set; }
    public SeverityLevel? DefaultSeverity { get; set; }
    public bool IsEnabled { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public ICollection<RiskEvaluationRuleResult> RuleResults { get; set; } = new List<RiskEvaluationRuleResult>();
}
