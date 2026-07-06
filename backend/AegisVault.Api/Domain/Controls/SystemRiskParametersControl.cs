using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.App;
using AegisVault.Api.Domain.Interfaces;
using AuditEventType = AegisVault.Api.Domain.Entities.Audit.AuditEventType;
using AuditSeverity = AegisVault.Api.Domain.Entities.Audit.AuditSeverity;
using AuditTargetType = AegisVault.Api.Domain.Entities.Audit.AuditTargetType;

namespace AegisVault.Api.Domain.Controls;

public class SystemRiskParametersControl
{
    private const string HighValueThreshold = "HIGH_VALUE_TRANSACTION_THRESHOLD";
    private const string MediumRiskThreshold = "MEDIUM_RISK_THRESHOLD";
    private const string HighRiskThreshold = "HIGH_RISK_THRESHOLD";
    private const string CriticalRiskThreshold = "CRITICAL_RISK_THRESHOLD";
    private const string RepeatedTransactionCount = "REPEATED_TRANSACTION_COUNT";
    private const string RepeatedActivityWindowHours = "REPEATED_ACTIVITY_WINDOW_HOURS";
    private static readonly Guid DevAdminUserId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static readonly SystemRiskParameterSeed[] DefaultParameters =
    [
        new(HighValueThreshold, "High-value transaction threshold", "10000", "1000", "50000", RiskParameterDataType.DECIMAL),
        new(MediumRiskThreshold, "Medium-risk transaction threshold", "2500", "100", "1000000", RiskParameterDataType.DECIMAL),
        new(HighRiskThreshold, "High-risk transaction threshold", "7500", "100", "1000000", RiskParameterDataType.DECIMAL),
        new(RepeatedTransactionCount, "Repeated transaction count", "3", "1", "20", RiskParameterDataType.INTEGER),
        new(RepeatedActivityWindowHours, "Repeated activity time window", "24", "1", "720", RiskParameterDataType.INTEGER),
    ];

    // SFR-6.3: hard platform limits an admin can never exceed
    private static readonly IReadOnlyDictionary<string, (decimal Min, decimal Max)> PlatformBounds =
        new Dictionary<string, (decimal, decimal)>(StringComparer.OrdinalIgnoreCase)
        {
            [HighValueThreshold] = (100m, 100000m),
            [MediumRiskThreshold] = (100m, 1000000m),
            [HighRiskThreshold] = (100m, 1000000m),
            [RepeatedTransactionCount] = (1m, 50m),
            [RepeatedActivityWindowHours] = (1m, 2160m),
        };

    private readonly iSystemRiskParametersReadMapper systemRiskParametersReadMapper;
    private readonly iSystemRiskParametersWriteMapper systemRiskParametersWriteMapper;
    private readonly iUserRiskThresholdReadMapper userRiskThresholdReadMapper;
    private readonly iUserRiskThresholdWriteMapper userRiskThresholdWriteMapper;

    private readonly AuditLogControl? auditLogControl;

    public SystemRiskParametersControl(
        iSystemRiskParametersReadMapper systemRiskParametersReadMapper,
        iSystemRiskParametersWriteMapper systemRiskParametersWriteMapper,
        iUserRiskThresholdReadMapper userRiskThresholdReadMapper,
        iUserRiskThresholdWriteMapper userRiskThresholdWriteMapper,
        AuditLogControl? auditLogControl = null)
    {
        this.systemRiskParametersReadMapper = systemRiskParametersReadMapper;
        this.systemRiskParametersWriteMapper = systemRiskParametersWriteMapper;
        this.userRiskThresholdReadMapper = userRiskThresholdReadMapper;
        this.userRiskThresholdWriteMapper = userRiskThresholdWriteMapper;
        this.auditLogControl = auditLogControl;
    }

    public Task EnsureDefaultsAsync(CancellationToken cancellationToken)
    {
        return systemRiskParametersWriteMapper.EnsureDefaultsAsync(DefaultParameters, null, cancellationToken);
    }

    public async Task<IReadOnlyList<RiskParameterResponse>> GetSystemParametersAsync(CancellationToken cancellationToken)
    {
        await EnsureDefaultsAsync(cancellationToken);
        var parameters = await systemRiskParametersReadMapper.GetAllAsync(cancellationToken);

        return parameters
            .Where(parameter => !IsDerivedParameter(parameter.ParameterCode))
            .Select(ToResponse)
            .ToList();
    }

    public async Task<IReadOnlyList<RiskParameterResponse>> UpdateSystemParametersAsync(
        Guid adminUserId,
        IReadOnlyList<UpdateSystemRiskParameterRequest> request,
        CancellationToken cancellationToken)
    {
        await EnsureAdminExistsAsync(adminUserId, cancellationToken);
        await systemRiskParametersWriteMapper.EnsureDefaultsAsync(DefaultParameters, adminUserId, cancellationToken);
        var parameters = await systemRiskParametersReadMapper.GetAllAsync(cancellationToken);
        var byCode = parameters.ToDictionary(parameter => parameter.ParameterCode, StringComparer.OrdinalIgnoreCase);
        var now = DateTimeOffset.UtcNow;

        foreach (var update in request)
        {
            if (IsDerivedParameter(update.ParameterCode))
            {
                throw new InvalidOperationException($"{update.ParameterCode} is derived from HIGH_RISK_THRESHOLD and cannot be updated directly.");
            }

            if (!byCode.TryGetValue(update.ParameterCode, out var parameter))
            {
                throw new InvalidOperationException($"Unknown risk parameter '{update.ParameterCode}'.");
            }

            ValidateSystemParameterUpdate(parameter, update);
            await systemRiskParametersWriteMapper.UpdateAsync(parameter, update.DefaultValue, update.MinValue, update.MaxValue, adminUserId, now, cancellationToken);

            // FR-7.1: system-wide parameter changes get audited
            await auditLogControl.AppendSafeAsync(
                AuditEventType.RISK_PARAMETER_UPDATED,
                AuditSeverity.MEDIUM,
                $"System risk parameter {parameter.ParameterCode} updated.",
                adminUserId,
                "ADMINISTRATOR",
                AuditTargetType.RISK_PARAMETER,
                parameter.ParameterId,
                new Dictionary<string, string?>
                {
                    ["parameterCode"] = parameter.ParameterCode,
                    ["defaultValue"] = update.DefaultValue,
                    ["minValue"] = update.MinValue,
                    ["maxValue"] = update.MaxValue,
                },
                cancellationToken);
        }

        return await GetSystemParametersAsync(cancellationToken);
    }

    public static bool IsDerivedParameter(string parameterCode)
    {
        return string.Equals(parameterCode, CriticalRiskThreshold, StringComparison.OrdinalIgnoreCase);
    }

    // Same guard as UserRiskThresholdsControl — don't auto-create the dev admin row in prod.
    private static bool IsDevelopment =>
        string.Equals(Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT"), "Development", StringComparison.OrdinalIgnoreCase);

    private async Task EnsureAdminExistsAsync(Guid adminUserId, CancellationToken cancellationToken)
    {
        if (IsDevelopment && adminUserId == DevAdminUserId)
        {
            await userRiskThresholdWriteMapper.EnsureUserAccountAsync(adminUserId, "dev-admin-22222222@aegis.local", "Admin", UserRole.ADMINISTRATOR, cancellationToken);
            return;
        }

        if (!await userRiskThresholdReadMapper.UserExistsAsync(adminUserId, cancellationToken))
        {
            throw new KeyNotFoundException("Admin user not found.");
        }
    }

    private static RiskParameterResponse ToResponse(SystemRiskParameterRow parameter) =>
        new(
            parameter.ParameterId,
            parameter.ParameterCode,
            parameter.ParameterName,
            parameter.DefaultValue,
            parameter.MinValue,
            parameter.MaxValue,
            parameter.DataType,
            parameter.UpdatedAt);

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
}

public sealed record UpdateSystemRiskParameterRequest(
    string ParameterCode,
    string DefaultValue,
    string? MinValue,
    string? MaxValue);

public sealed record RiskParameterResponse(
    Guid ParameterId,
    string ParameterCode,
    string ParameterName,
    string? DefaultValue,
    string? MinValue,
    string? MaxValue,
    string DataType,
    DateTimeOffset UpdatedAt);
