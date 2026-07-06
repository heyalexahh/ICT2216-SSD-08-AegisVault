using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.Audit;
using AegisVault.Api.Domain.Entities.App;
using AegisVault.Api.Domain.Interfaces;
using AuditEventType = AegisVault.Api.Domain.Entities.Audit.AuditEventType;
using AuditSeverity = AegisVault.Api.Domain.Entities.Audit.AuditSeverity;
using AuditTargetType = AegisVault.Api.Domain.Entities.Audit.AuditTargetType;

namespace AegisVault.Api.Domain.Controls;

public class UserRiskThresholdsControl
{
    private static readonly Guid DevUserId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid DevAdminUserId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid DevAuditorUserId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    private readonly iSystemRiskParametersReadMapper systemRiskParametersReadMapper;
    private readonly iUserRiskThresholdReadMapper userRiskThresholdReadMapper;
    private readonly iUserRiskThresholdWriteMapper userRiskThresholdWriteMapper;
    private readonly SystemRiskParametersControl systemRiskParametersControl;
<<<<<<< HEAD

=======
>>>>>>> origin/dev
    private readonly AuditLogControl? auditLogControl;

    public UserRiskThresholdsControl(
        iSystemRiskParametersReadMapper systemRiskParametersReadMapper,
        iUserRiskThresholdReadMapper userRiskThresholdReadMapper,
        iUserRiskThresholdWriteMapper userRiskThresholdWriteMapper,
        SystemRiskParametersControl systemRiskParametersControl,
        AuditLogControl? auditLogControl = null)
    {
        this.systemRiskParametersReadMapper = systemRiskParametersReadMapper;
        this.userRiskThresholdReadMapper = userRiskThresholdReadMapper;
        this.userRiskThresholdWriteMapper = userRiskThresholdWriteMapper;
        this.systemRiskParametersControl = systemRiskParametersControl;
        this.auditLogControl = auditLogControl;
    }

    public async Task<UserRiskThresholdResponse> GetUserThresholdsAsync(Guid userId, CancellationToken cancellationToken)
    {
        await EnsureUserExistsAsync(userId, cancellationToken);
        await systemRiskParametersControl.EnsureDefaultsAsync(cancellationToken);
        var parameters = await systemRiskParametersReadMapper.GetAllAsync(cancellationToken);
        var thresholds = (await userRiskThresholdReadMapper.GetByUserIdAsync(userId, cancellationToken))
            .ToDictionary(threshold => threshold.ParameterId);

        var values = parameters
            .Where(parameter => !SystemRiskParametersControl.IsDerivedParameter(parameter.ParameterCode))
            .Select(parameter =>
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
            })
            .ToList();

        return new UserRiskThresholdResponse(userId, values);
    }

    public async Task<UserRiskThresholdResponse> UpdateUserThresholdsAsync(
        Guid userId,
        IReadOnlyList<UpdateUserRiskThresholdRequest> request,
        CancellationToken cancellationToken)
    {
        await EnsureUserExistsAsync(userId, cancellationToken);
        await systemRiskParametersControl.EnsureDefaultsAsync(cancellationToken);
        var parameters = await systemRiskParametersReadMapper.GetAllAsync(cancellationToken);
        var byCode = parameters.ToDictionary(parameter => parameter.ParameterCode, StringComparer.OrdinalIgnoreCase);
        var now = DateTimeOffset.UtcNow;

        foreach (var update in request)
        {
            if (SystemRiskParametersControl.IsDerivedParameter(update.ParameterCode))
            {
                throw new InvalidOperationException($"{update.ParameterCode} is derived from HIGH_RISK_THRESHOLD and cannot be updated directly.");
            }

            if (!byCode.TryGetValue(update.ParameterCode, out var parameter))
            {
                throw new InvalidOperationException($"Unknown risk parameter '{update.ParameterCode}'.");
            }

            ValidateParameterValue(parameter, update.ThresholdValue);
            await userRiskThresholdWriteMapper.UpsertAsync(userId, parameter.ParameterId, update.ThresholdValue, now, cancellationToken);
<<<<<<< HEAD

            // FR-7.1: user threshold changes get audited
            await auditLogControl.AppendSafeAsync(
                AuditEventType.RISK_PARAMETER_UPDATED,
                AuditSeverity.LOW,
                $"User risk threshold {parameter.ParameterCode} updated.",
=======
            await auditLogControl.AppendSafeAsync(
                AuditEventType.RISK_PARAMETER_UPDATED,
                AuditSeverity.MEDIUM,
                "User risk threshold updated.",
>>>>>>> origin/dev
                userId,
                "USER",
                AuditTargetType.RISK_PARAMETER,
                parameter.ParameterId,
                new Dictionary<string, string?>
                {
                    ["parameterCode"] = parameter.ParameterCode,
<<<<<<< HEAD
                    ["thresholdValue"] = update.ThresholdValue,
=======
                    ["scope"] = "USER_THRESHOLD",
>>>>>>> origin/dev
                },
                cancellationToken);
        }

        await userRiskThresholdWriteMapper.SaveChangesAsync(cancellationToken);
        return await GetUserThresholdsAsync(userId, cancellationToken);
    }

    // Only seed the placeholder dev accounts when running locally — prod should never
    // have these well-known UUIDs lying around in the user table.
    private static bool IsDevelopment =>
        string.Equals(Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT"), "Development", StringComparison.OrdinalIgnoreCase);

    private async Task EnsureUserExistsAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (IsDevelopment && userId == DevUserId)
        {
            await userRiskThresholdWriteMapper.EnsureUserAccountAsync(userId, "dev-user-11111111@aegis.local", "Standard User", UserRole.USER, cancellationToken);
            return;
        }

        if (IsDevelopment && userId == DevAdminUserId)
        {
            await userRiskThresholdWriteMapper.EnsureUserAccountAsync(userId, "dev-admin-22222222@aegis.local", "Admin", UserRole.ADMINISTRATOR, cancellationToken);
            return;
        }

        if (IsDevelopment && userId == DevAuditorUserId)
        {
            await userRiskThresholdWriteMapper.EnsureUserAccountAsync(userId, "dev-auditor-33333333@aegis.local", "Auditor", UserRole.AUDITOR, cancellationToken);
            return;
        }

        if (!await userRiskThresholdReadMapper.UserExistsAsync(userId, cancellationToken))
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

public sealed record UpdateUserRiskThresholdRequest(string ParameterCode, string ThresholdValue);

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
