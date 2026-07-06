using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Data.Interfaces.App;

public interface iSystemRiskParametersReadMapper
{
    Task<IReadOnlyList<SystemRiskParameterRow>> GetAllAsync(CancellationToken cancellationToken);
}

public sealed record SystemRiskParameterRow(
    Guid ParameterId,
    string ParameterCode,
    string ParameterName,
    string? DefaultValue,
    string? MinValue,
    string? MaxValue,
    string DataType,
    DateTimeOffset UpdatedAt);
