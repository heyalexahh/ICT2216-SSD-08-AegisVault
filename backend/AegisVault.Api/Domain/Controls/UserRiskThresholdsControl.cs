using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Domain.Controls;

public class UserRiskThresholdsControl
{
    private const string HighValueThreshold = "HIGH_VALUE_TRANSACTION_THRESHOLD";
    private const string MediumRiskThreshold = "MEDIUM_RISK_THRESHOLD";
    private const string HighRiskThreshold = "HIGH_RISK_THRESHOLD";
    private const string CriticalRiskThreshold = "CRITICAL_RISK_THRESHOLD";
    private const string RepeatedTransactionCount = "REPEATED_TRANSACTION_COUNT";
    private const string RepeatedActivityWindowHours = "REPEATED_ACTIVITY_WINDOW_HOURS";
    private static readonly Guid DevUserId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid DevAdminUserId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid DevAuditorUserId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    private static readonly SystemRiskParameterSeed[] DefaultParameters =
    [
        new(HighValueThreshold, "High-value transaction threshold", "10000", "1000", "50000", RiskParameterDataType.DECIMAL),
        new(MediumRiskThreshold, "Medium-risk transaction threshold", "2500", "100", "1000000", RiskParameterDataType.DECIMAL),
        new(HighRiskThreshold, "High-risk transaction threshold", "7500", "100", "1000000", RiskParameterDataType.DECIMAL),
        new(CriticalRiskThreshold, "Critical-risk approval threshold", "10000", "1000", "50000", RiskParameterDataType.DECIMAL),
        new(RepeatedTransactionCount, "Repeated transaction count", "3", "1", "20", RiskParameterDataType.INTEGER),
        new(RepeatedActivityWindowHours, "Repeated activity time window", "24", "1", "720", RiskParameterDataType.INTEGER),
    ];

    // SFR-6.3 — hard platform limits an admin can never exceed when setting a parameter's bounds. CRITICAL and HIGH get zero slack (limits equal their seed min/max) because widening them would let high-value transactions escape the high-risk tier and bypass mandatory re-authentication.
    private static readonly IReadOnlyDictionary<string, (decimal Min, decimal Max)> PlatformBounds =
        new Dictionary<string, (decimal, decimal)>(StringComparer.OrdinalIgnoreCase)
        {
            [HighValueThreshold] = (100m, 100000m),
            [MediumRiskThreshold] = (100m, 1000000m),
            [HighRiskThreshold] = (100m, 1000000m),
            [CriticalRiskThreshold] = (1000m, 50000m),
            [RepeatedTransactionCount] = (1m, 50m),
            [RepeatedActivityWindowHours] = (1m, 2160m),
        };

    private readonly ISystemRiskParametersMapper systemRiskParametersMapper;
    private readonly IUserRiskThresholdMapper userRiskThresholdMapper;

    public UserRiskThresholdsControl(
        ISystemRiskParametersMapper systemRiskParametersMapper,
        IUserRiskThresholdMapper userRiskThresholdMapper)
    {
        this.systemRiskParametersMapper = systemRiskParametersMapper;
        this.userRiskThresholdMapper = userRiskThresholdMapper;
    }

    public async Task<IReadOnlyList<RiskParameterResponse>> GetSystemParametersAsync(CancellationToken cancellationToken)
    {
        await systemRiskParametersMapper.EnsureDefaultsAsync(DefaultParameters, null, cancellationToken);
        var parameters = await systemRiskParametersMapper.GetAllAsync(cancellationToken);

        return parameters
            .Select(parameter => new RiskParameterResponse(
                parameter.ParameterId,
                parameter.ParameterCode,
                parameter.ParameterName,
                parameter.DefaultValue,
                parameter.MinValue,
                parameter.MaxValue,
                parameter.DataType,
                parameter.UpdatedAt))
            .ToList();
    }

    public async Task<IReadOnlyList<RiskParameterResponse>> UpdateSystemParametersAsync(
        Guid adminUserId,
        IReadOnlyList<UpdateSystemRiskParameterRequest> request,
        CancellationToken cancellationToken)
    {
        await EnsureUserExistsAsync(adminUserId, cancellationToken);
        await systemRiskParametersMapper.EnsureDefaultsAsync(DefaultParameters, adminUserId, cancellationToken);
        var parameters = await systemRiskParametersMapper.GetAllAsync(cancellationToken);
        var byCode = parameters.ToDictionary(parameter => parameter.ParameterCode, StringComparer.OrdinalIgnoreCase);
        var now = DateTimeOffset.UtcNow;

        foreach (var update in request)
        {
            if (!byCode.TryGetValue(update.ParameterCode, out var parameter))
            {
                throw new InvalidOperationException($"Unknown risk parameter '{update.ParameterCode}'.");
            }

            ValidateSystemParameterUpdate(parameter, update);
            await systemRiskParametersMapper.UpdateAsync(parameter, update.DefaultValue, update.MinValue, update.MaxValue, adminUserId, now, cancellationToken);
        }

        return await GetSystemParametersAsync(cancellationToken);
    }

    public async Task<UserRiskThresholdResponse> GetUserThresholdsAsync(Guid userId, CancellationToken cancellationToken)
    {
        await EnsureUserExistsAsync(userId, cancellationToken);
        await systemRiskParametersMapper.EnsureDefaultsAsync(DefaultParameters, null, cancellationToken);
        var parameters = await systemRiskParametersMapper.GetAllAsync(cancellationToken);
        var thresholds = (await userRiskThresholdMapper.GetByUserIdAsync(userId, cancellationToken))
            .ToDictionary(threshold => threshold.ParameterId);

        var values = parameters.Select(parameter =>
        {
            thresholds.TryGetValue(parameter.ParameterId, out var threshold);
            return new UserRiskThresholdItemResponse(
                parameter.ParameterId,
                parameter.ParameterCode,
                parameter.ParameterName,
                threshold?.ThresholdValue ?? parameter.DefaultValue ?? string.Empty,
                parameter.DefaultValue,
                parameter.MinValue,
                parameter.MaxValue,
                threshold is not null,
                threshold?.UpdatedAt ?? parameter.UpdatedAt);
        }).ToList();

        return new UserRiskThresholdResponse(userId, values);
    }

    public async Task<UserRiskThresholdResponse> UpdateUserThresholdsAsync(
        Guid userId,
        IReadOnlyList<UpdateUserRiskThresholdRequest> request,
        CancellationToken cancellationToken)
    {
        await EnsureUserExistsAsync(userId, cancellationToken);
        await systemRiskParametersMapper.EnsureDefaultsAsync(DefaultParameters, null, cancellationToken);
        var parameters = await systemRiskParametersMapper.GetAllAsync(cancellationToken);
        var byCode = parameters.ToDictionary(parameter => parameter.ParameterCode, StringComparer.OrdinalIgnoreCase);
        var now = DateTimeOffset.UtcNow;

        foreach (var update in request)
        {
            if (!byCode.TryGetValue(update.ParameterCode, out var parameter))
            {
                throw new InvalidOperationException($"Unknown risk parameter '{update.ParameterCode}'.");
            }

            ValidateParameterValue(parameter, update.ThresholdValue);
            await userRiskThresholdMapper.UpsertAsync(userId, parameter.ParameterId, update.ThresholdValue, now, cancellationToken);
        }

        await userRiskThresholdMapper.SaveChangesAsync(cancellationToken);
        return await GetUserThresholdsAsync(userId, cancellationToken);
    }

    private async Task EnsureUserExistsAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (userId == DevUserId)
        {
            await userRiskThresholdMapper.EnsureUserAccountAsync(userId, "dev-user-11111111@aegis.local", "Standard User", UserRole.USER, cancellationToken);
            return;
        }

        if (userId == DevAdminUserId)
        {
            await userRiskThresholdMapper.EnsureUserAccountAsync(userId, "dev-admin-22222222@aegis.local", "Admin", UserRole.ADMINISTRATOR, cancellationToken);
            return;
        }

        if (userId == DevAuditorUserId)
        {
            await userRiskThresholdMapper.EnsureUserAccountAsync(userId, "dev-auditor-33333333@aegis.local", "Auditor", UserRole.AUDITOR, cancellationToken);
            return;
        }

        if (!await userRiskThresholdMapper.UserExistsAsync(userId, cancellationToken))
        {
            throw new KeyNotFoundException("User not found.");
        }
    }

    private static void ValidateParameterValue(SystemRiskParameterRow parameter, string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException($"{parameter.ParameterCode} requires a value.");
        }

        if (parameter.DataType == RiskParameterDataType.INTEGER.ToString())
        {
            if (!int.TryParse(value, out var parsed))
            {
                throw new InvalidOperationException($"{parameter.ParameterCode} must be an integer.");
            }

            ValidateRange(parameter, parsed);
            return;
        }

        if (parameter.DataType == RiskParameterDataType.DECIMAL.ToString())
        {
            if (!decimal.TryParse(value, out var parsed))
            {
                throw new InvalidOperationException($"{parameter.ParameterCode} must be a decimal number.");
            }

            ValidateRange(parameter, parsed);
        }
    }

    private static void ValidateSystemParameterUpdate(SystemRiskParameterRow parameter, UpdateSystemRiskParameterRequest update)
    {
        if (string.IsNullOrWhiteSpace(update.DefaultValue))
        {
            throw new InvalidOperationException($"{parameter.ParameterCode} requires a value.");
        }

        if (!TryParseParameterValue(parameter, update.DefaultValue, out var defaultValue))
        {
            throw new InvalidOperationException($"{parameter.ParameterCode} has an invalid default value.");
        }

        var minValue = update.MinValue ?? parameter.MinValue;
        var maxValue = update.MaxValue ?? parameter.MaxValue;

        if (decimal.TryParse(minValue, out var min) && decimal.TryParse(maxValue, out var max) && min > max)
        {
            throw new InvalidOperationException($"{parameter.ParameterCode} minimum cannot exceed maximum.");
        }

        if (decimal.TryParse(minValue, out min) && defaultValue < min)
        {
            throw new InvalidOperationException($"{parameter.ParameterCode} default value must be at least {min}.");
        }

        if (decimal.TryParse(maxValue, out max) && defaultValue > max)
        {
            throw new InvalidOperationException($"{parameter.ParameterCode} default value must be at most {max}.");
        }

        EnforcePlatformBounds(parameter.ParameterCode, defaultValue, minValue, maxValue);
    }

    // SFR-6.3 — reject any bound that falls outside the platform limits. The message stays generic on purpose so probing it cannot reveal the exact ceilings.
    private static void EnforcePlatformBounds(string parameterCode, decimal defaultValue, string? minValue, string? maxValue)
    {
        if (!PlatformBounds.TryGetValue(parameterCode, out var bounds))
        {
            return;
        }

        var outOfRange = (decimal.TryParse(minValue, out var min) && min < bounds.Min)
            || (decimal.TryParse(maxValue, out var max) && max > bounds.Max)
            || defaultValue < bounds.Min
            || defaultValue > bounds.Max;

        if (outOfRange)
        {
            throw new InvalidOperationException($"{parameterCode} min/max must stay within platform-enforced bounds.");
        }
    }

    private static bool TryParseParameterValue(SystemRiskParameterRow parameter, string value, out decimal parsed)
    {
        parsed = 0;
        if (parameter.DataType == RiskParameterDataType.INTEGER.ToString())
        {
            if (!int.TryParse(value, out var integerValue))
            {
                return false;
            }

            parsed = integerValue;
            return true;
        }

        return parameter.DataType != RiskParameterDataType.DECIMAL.ToString() || decimal.TryParse(value, out parsed);
    }

    private static void ValidateRange(SystemRiskParameterRow parameter, decimal value)
    {
        if (decimal.TryParse(parameter.MinValue, out var min) && value < min)
        {
            throw new InvalidOperationException($"{parameter.ParameterCode} must be at least {min}.");
        }

        if (decimal.TryParse(parameter.MaxValue, out var max) && value > max)
        {
            throw new InvalidOperationException($"{parameter.ParameterCode} must be at most {max}.");
        }
    }

}

public sealed record UpdateSystemRiskParameterRequest(
    string ParameterCode,
    string DefaultValue,
    string? MinValue,
    string? MaxValue);

public sealed record UpdateUserRiskThresholdRequest(string ParameterCode, string ThresholdValue);

public sealed record RiskParameterResponse(
    Guid ParameterId,
    string ParameterCode,
    string ParameterName,
    string? DefaultValue,
    string? MinValue,
    string? MaxValue,
    string DataType,
    DateTimeOffset UpdatedAt);

public sealed record UserRiskThresholdResponse(Guid UserId, IReadOnlyList<UserRiskThresholdItemResponse> Thresholds);

public sealed record UserRiskThresholdItemResponse(
    Guid ParameterId,
    string ParameterCode,
    string ParameterName,
    string EffectiveValue,
    string? SystemDefaultValue,
    string? MinValue,
    string? MaxValue,
    bool IsUserOverride,
    DateTimeOffset UpdatedAt);
