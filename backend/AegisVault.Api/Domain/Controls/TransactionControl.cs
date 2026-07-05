using System.Security.Cryptography;
using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.App;
using AegisVault.Api.Domain.Interfaces;

namespace AegisVault.Api.Domain.Controls;

/// <summary>Handles transaction submission, risk evaluation, and transaction history.</summary>
public class TransactionControl
{
    private readonly ITransactionRecordMapper transactionMapper;
    private readonly iRiskEvaluationReadMapper riskEvaluationReadMapper;
    private readonly RiskEvaluationControl riskEvaluationControl;
    private readonly iReauthentication reauthenticationControl;
    private readonly INotificationSender notification;

    public TransactionControl(
        ITransactionRecordMapper transactionMapper,
        iRiskEvaluationReadMapper riskEvaluationReadMapper,
        RiskEvaluationControl riskEvaluationControl,
        iReauthentication reauthenticationControl,
        INotificationSender notification)
    {
        this.transactionMapper = transactionMapper;
        this.riskEvaluationReadMapper = riskEvaluationReadMapper;
        this.riskEvaluationControl = riskEvaluationControl;
        this.reauthenticationControl = reauthenticationControl;
        this.notification = notification;
    }

    public async Task<TransactionResponse> SubmitTransactionAsync(
        Guid userId,
        SubmitTransactionRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.RecipientAddress))
        {
            throw new InvalidOperationException("Recipient address is required.");
        }

        var now = DateTimeOffset.UtcNow;
        var record = new TransactionRecord
        {
            TransactionId = Guid.NewGuid(),
            WalletProfileId = request.WalletProfileId,
            SubmittedByUserId = userId,
            Amount = request.Amount,
            NetworkType = request.NetworkType,
            TransactionHash = await GenerateUniqueSimulatedTransactionHashAsync(cancellationToken),
            RecipientAddress = request.RecipientAddress.Trim(),
            TransactionTimestamp = request.TransactionTimestamp,
            SourceType = TransactionSourceType.MANUAL,
            TransactionStatus = TransactionStatus.SUBMITTED,
            CreatedAt = now,
            UpdatedAt = now
        };

        await transactionMapper.InsertTransactionRecordAsync(record, cancellationToken);

        var evaluation = await riskEvaluationControl.CreateRiskEvaluationAsync(record, userId, cancellationToken);
        record.TransactionStatus = evaluation.RiskLevel is RiskLevel.HIGH or RiskLevel.CRITICAL
            ? TransactionStatus.PENDING_APPROVAL
            : TransactionStatus.APPROVED;

        await transactionMapper.UpdateTransactionStatusAsync(record.TransactionId, record.TransactionStatus, cancellationToken);

        Guid? pendingChallengeId = null;
        if (record.TransactionStatus == TransactionStatus.PENDING_APPROVAL)
        {
            var challenge = await reauthenticationControl.InitiateChallengeAsync(
                userId,
                ReauthPurpose.HIGH_RISK_TRANSACTION_APPROVAL,
                record.TransactionId);
            pendingChallengeId = challenge.ReauthChallengeId;
        }

        // FR-5.2
        await notification.SendInAppNotificationAsync(
            userId,
            record.TransactionStatus == TransactionStatus.PENDING_APPROVAL
                ? NotificationEventType.HIGH_RISK_TRANSACTION
                : NotificationEventType.TRANSACTION_SUBMITTED,
            "Transaction submitted",
            $"Transaction {record.TransactionId} classified as {evaluation.RiskLevel}.",
            cancellationToken);

        return ToResponse(record, evaluation.RiskLevel, evaluation.RiskScore, pendingChallengeId);
    }

    public async Task<TransactionResponse> GetTransactionAsync(Guid userId, Guid transactionId, CancellationToken cancellationToken)
    {
        var record = await transactionMapper.FindTransactionByIdAsync(transactionId, cancellationToken);
        if (record is null || record.SubmittedByUserId != userId)
        {
            throw new KeyNotFoundException("Transaction not found.");
        }

        var evaluation = await riskEvaluationReadMapper.FindCurrentByTransactionIdAsync(transactionId, cancellationToken);
        return ToResponse(record, evaluation?.RiskLevel, evaluation?.RiskScore, null);
    }

    public async Task<IReadOnlyList<TransactionResponse>> GetTransactionHistoryAsync(
        Guid userId,
        TransactionHistoryQuery query,
        CancellationToken cancellationToken)
    {
        var records = (await transactionMapper.FindTransactionsByUserIdAsync(userId, cancellationToken)).AsEnumerable();

        if (query.WalletProfileId.HasValue)
        {
            records = records.Where(transaction => transaction.WalletProfileId == query.WalletProfileId.Value);
        }

        if (query.FromDate.HasValue)
        {
            records = records.Where(transaction => transaction.TransactionTimestamp >= query.FromDate.Value);
        }

        if (query.ToDate.HasValue)
        {
            records = records.Where(transaction => transaction.TransactionTimestamp <= query.ToDate.Value);
        }

        if (query.StatusFilter.HasValue)
        {
            records = records.Where(transaction => transaction.TransactionStatus == query.StatusFilter.Value);
        }

        var orderedRecords = records
            .OrderByDescending(transaction => transaction.TransactionTimestamp)
            .ToList();

        var evaluations = await riskEvaluationReadMapper.FindCurrentByTransactionIdsAsync(
            orderedRecords.Select(transaction => transaction.TransactionId).ToList(),
            cancellationToken);

        return orderedRecords
            .Select(transaction =>
            {
                evaluations.TryGetValue(transaction.TransactionId, out var evaluation);
                return ToResponse(transaction, evaluation?.RiskLevel, evaluation?.RiskScore, null);
            })
            .ToList();
    }

    private static TransactionResponse ToResponse(
        TransactionRecord record,
        RiskLevel? riskLevel,
        decimal? riskScore,
        Guid? pendingReauthChallengeId) =>
        new(
            record.TransactionId,
            record.WalletProfileId,
            record.Amount,
            record.NetworkType,
            record.TransactionHash,
            record.RecipientAddress,
            record.TransactionTimestamp,
            record.TransactionStatus,
            riskLevel,
            riskScore,
            pendingReauthChallengeId);

    private async Task<string> GenerateUniqueSimulatedTransactionHashAsync(CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 10; attempt++)
        {
            var hash = GenerateSimulatedTransactionHash();
            if (!await transactionMapper.TransactionHashExistsAsync(hash, cancellationToken))
            {
                return hash;
            }
        }

        throw new InvalidOperationException("Unable to generate a unique transaction hash.");
    }

    private static string GenerateSimulatedTransactionHash()
    {
        Span<byte> bytes = stackalloc byte[32];
        RandomNumberGenerator.Fill(bytes);
        return $"0x{Convert.ToHexString(bytes).ToLowerInvariant()}";
    }
}

public sealed record SubmitTransactionRequest(
    Guid WalletProfileId,
    decimal Amount,
    NetworkType NetworkType,
    string RecipientAddress,
    DateTimeOffset? TransactionTimestamp);

public sealed record TransactionHistoryQuery(
    Guid? WalletProfileId,
    DateTimeOffset? FromDate,
    DateTimeOffset? ToDate,
    TransactionStatus? StatusFilter);

public sealed record TransactionResponse(
    Guid TransactionId,
    Guid WalletProfileId,
    decimal Amount,
    NetworkType NetworkType,
    string? TransactionHash,
    string? RecipientAddress,
    DateTimeOffset? TransactionTimestamp,
    TransactionStatus TransactionStatus,
    RiskLevel? RiskLevel,
    decimal? RiskScore,
    Guid? PendingReauthChallengeId);
