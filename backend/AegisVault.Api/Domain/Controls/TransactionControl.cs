using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Domain.Controls;

/// <summary>FR-4.1 / FR-4.2 / FR-4.3 / FR-5.1.</summary>
public class TransactionControl
{
    private readonly ITransactionRecordMapper transactionMapper;
    private readonly RiskEvaluationControl riskEvaluationControl;
    private readonly ReauthenticationControl reauthenticationControl;
    private readonly INotificationSender notification;

    public TransactionControl(
        ITransactionRecordMapper transactionMapper,
        RiskEvaluationControl riskEvaluationControl,
        ReauthenticationControl reauthenticationControl,
        INotificationSender notification)
    {
        this.transactionMapper = transactionMapper;
        this.riskEvaluationControl = riskEvaluationControl;
        this.reauthenticationControl = reauthenticationControl;
        this.notification = notification;
    }

    public async Task<TransactionResponse> SubmitTransactionAsync(
        Guid userId, SubmitTransactionRequest request, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var record = new TransactionRecord
        {
            TransactionId = Guid.NewGuid(),
            WalletProfileId = request.WalletProfileId,
            SubmittedByUserId = userId,
            Amount = request.Amount,
            NetworkType = request.NetworkType,
            TransactionHash = request.TransactionHash,
            TransactionTimestamp = request.TransactionTimestamp,
            SourceType = TransactionSourceType.MANUAL,
            TransactionStatus = TransactionStatus.PENDING,
            CreatedAt = now,
            UpdatedAt = now
        };

        await transactionMapper.InsertTransactionRecordAsync(record, cancellationToken);

        // FR-4.2 / FR-4.3
        var evaluation = await riskEvaluationControl.CreateRiskEvaluationAsync(record, userId, cancellationToken);

        record.TransactionStatus = evaluation.RiskLevel switch
        {
            RiskLevel.LOW => TransactionStatus.LOW_RISK,
            RiskLevel.MEDIUM => TransactionStatus.MEDIUM_RISK,
            _ => TransactionStatus.HIGH_RISK
        };
        await transactionMapper.UpdateTransactionStatusAsync(record.TransactionId, record.TransactionStatus, cancellationToken);

        Guid? pendingChallengeId = null;
        if (record.TransactionStatus == TransactionStatus.HIGH_RISK)
        {
            // FR-4.4
            var challenge = await reauthenticationControl.CreateChallengeAsync(
                userId, record.TransactionId, ReauthenticationPurpose.HIGH_RISK_TRANSACTION_APPROVAL, cancellationToken);
            pendingChallengeId = challenge.ReauthChallengeId;
        }

        // FR-5.2
        await notification.SendInAppNotificationAsync(
            userId,
            record.TransactionStatus == TransactionStatus.HIGH_RISK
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
            throw new KeyNotFoundException("Transaction not found.");

        return ToResponse(record, null, null, null);
    }

    public async Task<IReadOnlyList<TransactionResponse>> GetTransactionHistoryAsync(
        Guid userId, TransactionHistoryQuery query, CancellationToken cancellationToken)
    {
        var records = (await transactionMapper.FindTransactionsByUserIdAsync(userId, cancellationToken)).AsEnumerable();

        if (query.WalletProfileId.HasValue)
            records = records.Where(t => t.WalletProfileId == query.WalletProfileId.Value);
        if (query.FromDate.HasValue)
            records = records.Where(t => t.TransactionTimestamp >= query.FromDate.Value);
        if (query.ToDate.HasValue)
            records = records.Where(t => t.TransactionTimestamp <= query.ToDate.Value);
        if (query.RiskFilter.HasValue)
            records = records.Where(t => t.TransactionStatus == query.RiskFilter.Value);

        return records
            .OrderByDescending(t => t.TransactionTimestamp)
            .Select(t => ToResponse(t, null, null, null))
            .ToList();
    }

    private static TransactionResponse ToResponse(
        TransactionRecord record, RiskLevel? riskLevel, decimal? riskScore, Guid? pendingReauthChallengeId) =>
        new(
            record.TransactionId,
            record.WalletProfileId,
            record.Amount,
            record.NetworkType,
            record.TransactionHash,
            record.TransactionTimestamp,
            record.TransactionStatus,
            riskLevel,
            riskScore,
            pendingReauthChallengeId);
}
