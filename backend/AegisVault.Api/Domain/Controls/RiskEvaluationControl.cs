using System.Text.Json;
using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Domain.Controls;

public class RiskEvaluationControl
{
    private const string MediumRiskThreshold = "MEDIUM_RISK_THRESHOLD";
    private const string HighValueTransactionThreshold = "HIGH_VALUE_TRANSACTION_THRESHOLD";

    private readonly iSystemRiskParametersReadMapper systemRiskParametersReadMapper;
    private readonly iUserRiskThresholdReadMapper userRiskThresholdReadMapper;
    private readonly iRiskEvaluationWriteMapper riskEvaluationWriteMapper;

    public RiskEvaluationControl(
        iSystemRiskParametersReadMapper systemRiskParametersReadMapper,
        iUserRiskThresholdReadMapper userRiskThresholdReadMapper,
        iRiskEvaluationWriteMapper riskEvaluationWriteMapper)
    {
        this.systemRiskParametersReadMapper = systemRiskParametersReadMapper;
        this.userRiskThresholdReadMapper = userRiskThresholdReadMapper;
        this.riskEvaluationWriteMapper = riskEvaluationWriteMapper;
    }

    public async Task<RiskEvaluation> CreateRiskEvaluationAsync(TransactionRecord record, Guid userId, CancellationToken cancellationToken)
    {
        var effectiveThresholds = await GetEffectiveThresholdsAsync(userId, cancellationToken);
        var medium = GetThreshold(effectiveThresholds, MediumRiskThreshold, 2500m);
        var high = GetThreshold(effectiveThresholds, HighValueTransactionThreshold, 10000m);
        var critical = high * 2m;

        var riskLevel = record.Amount > critical
            ? RiskLevel.CRITICAL
            : record.Amount >= high
                ? RiskLevel.HIGH
                : record.Amount >= medium
                    ? RiskLevel.MEDIUM
                    : RiskLevel.LOW;

        var evaluation = new RiskEvaluation
        {
            RiskEvaluationId = Guid.NewGuid(),
            TransactionId = record.TransactionId,
            RiskLevel = riskLevel,
            RiskScore = riskLevel switch
            {
                RiskLevel.CRITICAL => 95m,
                RiskLevel.HIGH => 80m,
                RiskLevel.MEDIUM => 50m,
                _ => 10m
            },
            RuleVersion = "amount-threshold-v1",
            ReasonSummary = $"Amount {record.Amount} evaluated against medium={medium}, high={high}, critical={critical}.",
            ThresholdSnapshot = JsonSerializer.Serialize(new
            {
                mediumRiskThreshold = medium,
                highValueTransactionThreshold = high,
                criticalRiskThreshold = critical
            }),
            IsCurrent = true,
            EvaluatedAt = DateTimeOffset.UtcNow
        };

        await riskEvaluationWriteMapper.InsertRiskEvaluationAsync(evaluation, cancellationToken);
        return evaluation;
    }

    private async Task<Dictionary<string, string>> GetEffectiveThresholdsAsync(Guid userId, CancellationToken cancellationToken)
    {
        var parameters = await systemRiskParametersReadMapper.GetAllAsync(cancellationToken);
        var userThresholds = (await userRiskThresholdReadMapper.GetByUserIdAsync(userId, cancellationToken))
            .ToDictionary(threshold => threshold.ParameterId);

        return parameters.ToDictionary(
            parameter => parameter.ParameterCode,
            parameter => userThresholds.TryGetValue(parameter.ParameterId, out var userThreshold)
                ? userThreshold.ThresholdValue
                : parameter.DefaultValue ?? string.Empty,
            StringComparer.OrdinalIgnoreCase);
    }

    private static decimal GetThreshold(IReadOnlyDictionary<string, string> thresholds, string code, decimal fallback)
    {
        return thresholds.TryGetValue(code, out var value) && decimal.TryParse(value, out var parsed)
            ? parsed
            : fallback;
    }
}
