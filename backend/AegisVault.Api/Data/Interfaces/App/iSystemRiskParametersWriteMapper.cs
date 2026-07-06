using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Data.Interfaces.App;

public interface iSystemRiskParametersWriteMapper
{
    Task EnsureDefaultsAsync(IEnumerable<SystemRiskParameterSeed> defaults, Guid? adminUserId, CancellationToken cancellationToken);
    Task UpdateAsync(SystemRiskParameterRow parameter, string defaultValue, string? minValue, string? maxValue, Guid adminUserId, DateTimeOffset updatedAt, CancellationToken cancellationToken);
}

public sealed record SystemRiskParameterSeed(
    string ParameterCode,
    string ParameterName,
    string DefaultValue,
    string MinValue,
    string MaxValue,
    RiskParameterDataType DataType);
