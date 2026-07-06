namespace AegisVault.Api.Domain.Entities.App;

public class UserRiskThreshold
{
    public Guid ThresholdId { get; set; }
    public Guid UserId { get; set; }
    public Guid ParameterId { get; set; }
    public string ThresholdValue { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public UserAccount? User { get; set; }
    public SystemRiskParameter? Parameter { get; set; }
}
