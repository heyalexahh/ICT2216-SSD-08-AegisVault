using System.Security.Cryptography;
using AegisVault.Api.Data.Interfaces.App;
<<<<<<< HEAD
using AegisVault.Api.Domain.Entities.App;
using AegisVault.Api.Domain.Interfaces;
using AuditEventType = AegisVault.Api.Domain.Entities.Audit.AuditEventType;
using AuditSeverity = AegisVault.Api.Domain.Entities.Audit.AuditSeverity;
using AuditTargetType = AegisVault.Api.Domain.Entities.Audit.AuditTargetType;
=======
using AegisVault.Api.Domain.Entities.Audit;
using AegisVault.Api.Domain.Entities.App;
using AegisVault.Api.Domain.Interfaces;
>>>>>>> origin/dev

namespace AegisVault.Api.Domain.Controls;

/// <summary>Handles transaction submission, risk evaluation, and transaction history.</summary>
public class TransactionControl
{
<<<<<<< HEAD
    private readonly iTransactionRecordMapper transactionMapper;
    private readonly iRiskEvaluationReadMapper riskEvaluationReadMapper;
    private readonly iWalletProfileMapper walletProfileMapper;
    private readonly RiskEvaluationControl riskEvaluationControl;
    private readonly iReauthentication reauthenticationControl;
    private readonly iNotificationSender notification;
    private readonly AuditLogControl? auditLogControl;
    private readonly iRateLimitCountersMapper? rateLimitMapper;

    // a legit user won't submit anywhere near this many a minute; it's here to stop a hijacked
    // session machine-gunning transactions
    private const int MaxSubmitsPerMinute = 30;

    public TransactionControl(
        iTransactionRecordMapper transactionMapper,
        iRiskEvaluationReadMapper riskEvaluationReadMapper,
        iWalletProfileMapper walletProfileMapper,
        RiskEvaluationControl riskEvaluationControl,
        iReauthentication reauthenticationControl,
        iNotificationSender notification,
        AuditLogControl? auditLogControl = null,
        iRateLimitCountersMapper? rateLimitMapper = null)
    {
        this.transactionMapper = transactionMapper;
        this.riskEvaluationReadMapper = riskEvaluationReadMapper;
        this.walletProfileMapper = walletProfileMapper;
=======
    private readonly ITransactionRecordMapper transactionMapper;
    private readonly iRiskEvaluationReadMapper riskEvaluationReadMapper;
    private readonly RiskEvaluationControl riskEvaluationControl;
    private readonly iReauthentication reauthenticationControl;
    private readonly INotificationSender notification;
    private readonly AuditLogControl? auditLogControl;

    public TransactionControl(
        ITransactionRecordMapper transactionMapper,
        iRiskEvaluationReadMapper riskEvaluationReadMapper,
        RiskEvaluationControl riskEvaluationControl,
        iReauthentication reauthenticationControl,
        INotificationSender notification,
        AuditLogControl? auditLogControl = null)
    {
        this.transactionMapper = transactionMapper;
        this.riskEvaluationReadMapper = riskEvaluationReadMapper;
>>>>>>> origin/dev
        this.riskEvaluationControl = riskEvaluationControl;
        this.reauthenticationControl = reauthenticationControl;
        this.notification = notification;
        this.auditLogControl = auditLogControl;
<<<<<<< HEAD
        this.rateLimitMapper = rateLimitMapper;
    }

    private async Task ThrottleSubmitsAsync(Guid userId)
    {
        if (rateLimitMapper is null) return;
        var count = await rateLimitMapper.IncrementAndGetAsync($"txnsubmit:{userId}", ScopeType.USER, ActionType.TRANSACTION_SUBMIT, 1);
        if (count > MaxSubmitsPerMinute)
        {
            throw new RateLimitExceededException("Too many transactions in a short time. Wait a moment and try again.");
        }
=======
>>>>>>> origin/dev
    }

    public async Task<TransactionResponse> SubmitTransactionAsync(
        Guid userId,
        SubmitTransactionRequest request,
        CancellationToken cancellationToken)
    {
<<<<<<< HEAD
        await ThrottleSubmitsAsync(userId);

=======
>>>>>>> origin/dev
        if (string.IsNullOrWhiteSpace(request.RecipientAddress))
        {
            throw new InvalidOperationException("Recipient address is required.");
        }

<<<<<<< HEAD
        // SFR-4.1: the wallet the transaction is charged against must belong to the
        // submitter. "not found" for someone else's wallet so ids can't be probed (IDOR guard).
        var wallet = await walletProfileMapper.GetByIdAsync(request.WalletProfileId, cancellationToken);
        if (wallet is null || wallet.UserId != userId)
        {
            throw new KeyNotFoundException("Wallet profile not found.");
        }

        if (!wallet.IsActive)
        {
            throw new InvalidOperationException("Cannot submit a transaction for a deactivated wallet profile.");
        }

=======
>>>>>>> origin/dev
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
<<<<<<< HEAD

        var evaluation = await riskEvaluationControl.CreateRiskEvaluationAsync(record, userId, cancellationToken);
=======
        await auditLogControl.AppendSafeAsync(
            AuditEventType.TRANSACTION_SUBMITTED,
            AuditSeverity.MEDIUM,
            "Transaction submitted.",
            userId,
            "USER",
            AuditTargetType.TRANSACTION_RECORD,
            record.TransactionId,
            new Dictionary<string, string?>
            {
                ["walletProfileId"] = record.WalletProfileId.ToString(),
                ["network"] = record.NetworkType.ToString(),
                ["amount"] = record.Amount.ToString("0.########"),
                ["recipientAddressHash"] = AuditEventSafeAppender.Sha256Hex(record.RecipientAddress),
            },
            cancellationToken);

        var evaluation = await riskEvaluationControl.CreateRiskEvaluationAsync(record, userId, cancellationToken);
        await auditLogControl.AppendSafeAsync(
            AuditEventType.RISK_EVALUATION_COMPLETED,
            evaluation.RiskLevel is RiskLevel.HIGH or RiskLevel.CRITICAL ? AuditSeverity.HIGH : AuditSeverity.LOW,
            "Transaction risk evaluation completed.",
            userId,
            "USER",
            AuditTargetType.TRANSACTION_RECORD,
            record.TransactionId,
            new Dictionary<string, string?>
            {
                ["riskEvaluationId"] = evaluation.RiskEvaluationId.ToString(),
                ["riskLevel"] = evaluation.RiskLevel.ToString(),
                ["riskScore"] = evaluation.RiskScore?.ToString("0.##"),
            },
            cancellationToken);
>>>>>>> origin/dev
        record.TransactionStatus = evaluation.RiskLevel is RiskLevel.HIGH or RiskLevel.CRITICAL
            ? TransactionStatus.PENDING_APPROVAL
            : TransactionStatus.APPROVED;

        await transactionMapper.UpdateTransactionStatusAsync(record.TransactionId, record.TransactionStatus, cancellationToken);
<<<<<<< HEAD
=======
        await auditLogControl.AppendSafeAsync(
            AuditEventType.TRANSACTION_STATUS_CHANGED,
            record.TransactionStatus == TransactionStatus.PENDING_APPROVAL ? AuditSeverity.HIGH : AuditSeverity.LOW,
            "Transaction status changed after risk evaluation.",
            userId,
            "USER",
            AuditTargetType.TRANSACTION_RECORD,
            record.TransactionId,
            new Dictionary<string, string?>
            {
                ["status"] = record.TransactionStatus.ToString(),
                ["riskLevel"] = evaluation.RiskLevel.ToString(),
            },
            cancellationToken);
>>>>>>> origin/dev

        Guid? pendingChallengeId = null;
        if (record.TransactionStatus == TransactionStatus.PENDING_APPROVAL)
        {
            var challenge = await reauthenticationControl.InitiateChallengeAsync(
                userId,
                ReauthPurpose.HIGH_RISK_TRANSACTION_APPROVAL,
                record.TransactionId);
            pendingChallengeId = challenge.ReauthChallengeId;
<<<<<<< HEAD
        }

        // FR-7.1: submission and high-risk classification get audited
        await auditLogControl.AppendSafeAsync(
            record.TransactionStatus == TransactionStatus.PENDING_APPROVAL
                ? AuditEventType.HIGH_RISK_TRANSACTION
                : AuditEventType.TRANSACTION_SUBMITTED,
            record.TransactionStatus == TransactionStatus.PENDING_APPROVAL ? AuditSeverity.HIGH : AuditSeverity.LOW,
            $"Transaction submitted and classified {evaluation.RiskLevel}.",
            userId,
            "USER",
            AuditTargetType.TRANSACTION_RECORD,
            record.TransactionId,
            new Dictionary<string, string?>
            {
                ["riskLevel"] = evaluation.RiskLevel.ToString(),
                ["riskScore"] = evaluation.RiskScore?.ToString(),
                ["network"] = record.NetworkType.ToString(),
            },
            cancellationToken);

=======
            await auditLogControl.AppendSafeAsync(
                AuditEventType.HIGH_RISK_TRANSACTION,
                AuditSeverity.CRITICAL,
                "High-risk transaction requires reauthentication approval.",
                userId,
                "USER",
                AuditTargetType.TRANSACTION_RECORD,
                record.TransactionId,
                new Dictionary<string, string?>
                {
                    ["riskLevel"] = evaluation.RiskLevel.ToString(),
                    ["reauthChallengeId"] = pendingChallengeId?.ToString(),
                },
                cancellationToken);
        }

>>>>>>> origin/dev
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

<<<<<<< HEAD
        var responses = orderedRecords
=======
        return orderedRecords
>>>>>>> origin/dev
            .Select(transaction =>
            {
                evaluations.TryGetValue(transaction.TransactionId, out var evaluation);
                return ToResponse(transaction, evaluation?.RiskLevel, evaluation?.RiskScore, null);
<<<<<<< HEAD
            });

        // FR-5.1: history is filterable by risk level too
        if (query.RiskLevelFilter.HasValue)
        {
            responses = responses.Where(response => response.RiskLevel == query.RiskLevelFilter.Value);
        }

        return responses.ToList();
=======
            })
            .ToList();
>>>>>>> origin/dev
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
<<<<<<< HEAD
    [System.ComponentModel.DataAnnotations.Required] Guid WalletProfileId,
    [System.ComponentModel.DataAnnotations.Range(typeof(decimal), "0.00000001", "1000000000")] decimal Amount,
    NetworkType NetworkType,
    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.RegularExpression("^0x[0-9a-fA-F]{40}$")] string RecipientAddress,
=======
    Guid WalletProfileId,
    decimal Amount,
    NetworkType NetworkType,
    string RecipientAddress,
>>>>>>> origin/dev
    DateTimeOffset? TransactionTimestamp);

public sealed record TransactionHistoryQuery(
    Guid? WalletProfileId,
    DateTimeOffset? FromDate,
    DateTimeOffset? ToDate,
<<<<<<< HEAD
    TransactionStatus? StatusFilter,
    RiskLevel? RiskLevelFilter = null);
=======
    TransactionStatus? StatusFilter);
>>>>>>> origin/dev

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
