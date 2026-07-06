using AegisVault.Api.Data.Interfaces.App;

namespace AegisVault.Tests.Fakes;

<<<<<<< HEAD
// in-memory params mapper, seeds defaults on first use and lets UpdateAsync overwrite them
public class FakeSystemRiskParametersMapper : iSystemRiskParametersMapper
=======
// In-memory ISystemRiskParametersMapper. EnsureDefaultsAsync seeds rows on first use and UpdateAsync overwrites them, enough to drive UserRiskThresholdsControl's validation.
public class FakeSystemRiskParametersMapper : ISystemRiskParametersMapper
>>>>>>> origin/dev
{
    private readonly Dictionary<string, SystemRiskParameterRow> _rows = new(StringComparer.OrdinalIgnoreCase);

    public Task EnsureDefaultsAsync(IEnumerable<SystemRiskParameterSeed> defaults, Guid? adminUserId, CancellationToken cancellationToken)
    {
        foreach (var seed in defaults)
        {
            if (_rows.ContainsKey(seed.ParameterCode)) continue;
            _rows[seed.ParameterCode] = new SystemRiskParameterRow(
                Guid.NewGuid(),
                seed.ParameterCode,
                seed.ParameterName,
                seed.DefaultValue,
                seed.MinValue,
                seed.MaxValue,
                seed.DataType.ToString(),
                DateTimeOffset.UtcNow);
        }
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<SystemRiskParameterRow>> GetAllAsync(CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<SystemRiskParameterRow>>(_rows.Values.ToList());

    public Task UpdateAsync(SystemRiskParameterRow parameter, string defaultValue, string? minValue, string? maxValue, Guid adminUserId, DateTimeOffset updatedAt, CancellationToken cancellationToken)
    {
        _rows[parameter.ParameterCode] = parameter with
        {
            DefaultValue = defaultValue,
            MinValue = minValue ?? parameter.MinValue,
            MaxValue = maxValue ?? parameter.MaxValue,
            UpdatedAt = updatedAt,
        };
        return Task.CompletedTask;
    }
}
