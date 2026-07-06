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
    private readonly iTrustedRecipientMapper trustedRecipientMapper;

    public RiskEvaluationControl(
        iSystemRiskParametersReadMapper systemRiskParametersReadMapper,
        iUserRiskThresholdReadMapper userRiskThresholdReadMapper,
        iRiskEvaluationWriteMapper riskEvaluationWriteMapper,
        iTrustedRecipientMapper trustedRecipientMapper)
    {
        this.systemRiskParametersReadMapper = systemRiskParametersReadMapper;
        this.userRiskThresholdReadMapper = userRiskThresholdReadMapper;
        this.riskEvaluationWriteMapper = riskEvaluationWriteMapper;
        this.trustedRecipientMapper = trustedRecipientMapper;
    }

    // FR-4.2/FR-4.3: classify every transaction LOW/MEDIUM/HIGH/CRITICAL. rules add reasons
    // so the UI can explain the result (NFR-4.2)
    public async Task<RiskEvaluation> CreateRiskEvaluationAsync(TransactionRecord record, Guid userId, CancellationToken cancellationToken)
    {
        var effectiveThresholds = await GetEffectiveThresholdsAsync(userId, cancellationToken);
        var medium = GetThreshold(effectiveThresholds, MediumRiskThreshold, 2500m);
        var high = GetThreshold(effectiveThresholds, HighValueTransactionThreshold, 10000m);
        var critical = high * 2m;

        var reasons = new List<string>();

        // rule 1: classify by the configured amount tiers
        var riskLevel = record.Amount > critical
            ? RiskLevel.CRITICAL
            : record.Amount >= high
                ? RiskLevel.HIGH
                : record.Amount >= medium
                    ? RiskLevel.MEDIUM
                    : RiskLevel.LOW;
        reasons.Add(riskLevel switch
        {
            RiskLevel.CRITICAL => $"Amount {record.Amount} exceeds the critical threshold ({critical}).",
            RiskLevel.HIGH => $"Amount {record.Amount} meets the high-value threshold ({high}).",
            RiskLevel.MEDIUM => $"Amount {record.Amount} meets the medium-risk threshold ({medium}).",
            _ => $"Amount {record.Amount} is below the medium-risk threshold ({medium})."
        });

        // rule 2: untrusted recipient bumps the classification one tier
        var untrustedRecipient = false;
        if (!string.IsNullOrWhiteSpace(record.RecipientAddress))
        {
            var trusted = await trustedRecipientMapper.GetByUserIdAsync(userId, includeRemoved: false, cancellationToken);
            untrustedRecipient = !trusted.Any(recipient =>
                recipient.Status == RecipientStatus.ACTIVE &&
                string.Equals(recipient.RecipientAddress, record.RecipientAddress, StringComparison.OrdinalIgnoreCase));
            if (untrustedRecipient)
            {
                riskLevel = Escalate(riskLevel);
                reasons.Add("Recipient is not on the trusted recipient list.");
            }
            else
            {
                reasons.Add("Recipient is on the trusted recipient list.");
            }
        }

        var baseScore = riskLevel switch
        {
            RiskLevel.CRITICAL => 95m,
            RiskLevel.HIGH => 80m,
            RiskLevel.MEDIUM => 50m,
            _ => 10m
        };

        var evaluation = new RiskEvaluation
        {
            RiskEvaluationId = Guid.NewGuid(),
            TransactionId = record.TransactionId,
            RiskLevel = riskLevel,
            RiskScore = Math.Min(100m, baseScore + (untrustedRecipient ? 5m : 0m)),
            RuleVersion = "composite-rules-v2",
            ReasonSummary = string.Join(' ', reasons),
            ThresholdSnapshot = JsonSerializer.Serialize(new
            {
                mediumRiskThreshold = medium,
                highValueTransactionThreshold = high,
                criticalRiskThreshold = critical,
                untrustedRecipient
            }),
            IsCurrent = true,
            EvaluatedAt = DateTimeOffset.UtcNow
        };

        await riskEvaluationWriteMapper.InsertRiskEvaluationAsync(evaluation, cancellationToken);
        return evaluation;
    }

    private static RiskLevel Escalate(RiskLevel level) => level switch
    {
        RiskLevel.LOW => RiskLevel.MEDIUM,
        RiskLevel.MEDIUM => RiskLevel.HIGH,
        RiskLevel.HIGH => RiskLevel.CRITICAL,
        _ => RiskLevel.CRITICAL,
    };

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
