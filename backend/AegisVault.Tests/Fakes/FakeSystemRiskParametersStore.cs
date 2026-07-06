using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Tests.Fakes;

// Combined in-memory backing store for SystemRiskParametersControl: implements the system-parameter
// read/write mappers plus the user-risk-threshold mappers it touches for admin existence checks.
public class FakeSystemRiskParametersStore :
    iSystemRiskParametersReadMapper,
    iSystemRiskParametersWriteMapper,
    iUserRiskThresholdReadMapper,
    iUserRiskThresholdWriteMapper
{
    public List<SystemRiskParameterRow> Rows { get; } = new();
    public bool UserExists { get; set; } = true;

    // ---- iSystemRiskParametersReadMapper ----
    public Task<IReadOnlyList<SystemRiskParameterRow>> GetAllAsync(CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<SystemRiskParameterRow>>(Rows.ToList());

    // ---- iSystemRiskParametersWriteMapper ----
    public Task EnsureDefaultsAsync(IEnumerable<SystemRiskParameterSeed> defaults, Guid? adminUserId, CancellationToken cancellationToken)
    {
        foreach (var seed in defaults)
        {
            if (Rows.Any(r => string.Equals(r.ParameterCode, seed.ParameterCode, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            Rows.Add(new SystemRiskParameterRow(
                Guid.NewGuid(),
                seed.ParameterCode,
                seed.ParameterName,
                seed.DefaultValue,
                seed.MinValue,
                seed.MaxValue,
                seed.DataType.ToString(),
                DateTimeOffset.UtcNow));
        }
        return Task.CompletedTask;
    }

    public Task UpdateAsync(SystemRiskParameterRow parameter, string defaultValue, string? minValue, string? maxValue, Guid adminUserId, DateTimeOffset updatedAt, CancellationToken cancellationToken)
    {
        var index = Rows.FindIndex(r => r.ParameterId == parameter.ParameterId);
        if (index >= 0)
        {
            Rows[index] = Rows[index] with
            {
                DefaultValue = defaultValue,
                MinValue = minValue ?? Rows[index].MinValue,
                MaxValue = maxValue ?? Rows[index].MaxValue,
                UpdatedAt = updatedAt,
            };
        }
        return Task.CompletedTask;
    }

    // ---- iUserRiskThresholdReadMapper ----
    public Task<bool> UserExistsAsync(Guid userId, CancellationToken cancellationToken) => Task.FromResult(UserExists);

    public Task<IReadOnlyList<UserRiskThreshold>> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<UserRiskThreshold>>(new List<UserRiskThreshold>());

    // ---- iUserRiskThresholdWriteMapper ----
    public Task EnsureUserAccountAsync(Guid userId, string email, string displayName, UserRole role, CancellationToken cancellationToken) => Task.CompletedTask;
    public Task UpsertAsync(Guid userId, Guid parameterId, string thresholdValue, DateTimeOffset updatedAt, CancellationToken cancellationToken) => Task.CompletedTask;
    public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
