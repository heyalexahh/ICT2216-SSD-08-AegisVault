namespace AegisVault.Api.Domain.Entities.App;

public class SystemRiskParameter
{
    public Guid ParameterId { get; set; }
    public string ParameterCode { get; set; } = string.Empty;
    public string ParameterName { get; set; } = string.Empty;
    public string? DefaultValue { get; set; }
    public string? MinValue { get; set; }
    public string? MaxValue { get; set; }
    public RiskParameterDataType DataType { get; set; }
    public Guid? UpdatedByAdminId { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public UserAccount? UpdatedByAdmin { get; set; }
    public ICollection<UserRiskThreshold> UserRiskThresholds { get; set; } = new List<UserRiskThreshold>();
}
