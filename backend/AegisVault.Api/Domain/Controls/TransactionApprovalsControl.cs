using System.Security.Cryptography;
using System.Text;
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

public class TransactionApprovalsControl
{
<<<<<<< HEAD
    private readonly iTransactionRecordMapper transactionMapper;
    private readonly iTransactionApprovalMapper approvalMapper;
    private readonly iReauthentication reauthenticationControl;
    private readonly AuditLogControl? auditLogControl;
    private readonly iNotificationSender notification;

    public TransactionApprovalsControl(
        iTransactionRecordMapper transactionMapper,
        iTransactionApprovalMapper approvalMapper,
        iReauthentication reauthenticationControl,
        iNotificationSender notification,
=======
    private readonly ITransactionRecordMapper transactionMapper;
    private readonly ITransactionApprovalMapper approvalMapper;
    private readonly iReauthentication reauthenticationControl;
    private readonly AuditLogControl? auditLogControl;

    public TransactionApprovalsControl(
        ITransactionRecordMapper transactionMapper,
        ITransactionApprovalMapper approvalMapper,
        iReauthentication reauthenticationControl,
>>>>>>> origin/dev
        AuditLogControl? auditLogControl = null)
    {
        this.transactionMapper = transactionMapper;
        this.approvalMapper = approvalMapper;
        this.reauthenticationControl = reauthenticationControl;
<<<<<<< HEAD
        this.notification = notification;
=======
>>>>>>> origin/dev
        this.auditLogControl = auditLogControl;
    }

    public async Task<TransactionApprovalResponse> ApproveTransactionAsync(
        Guid userId,
        Guid transactionId,
        ApproveTransactionRequest request,
        CancellationToken cancellationToken)
    {
        var transaction = await transactionMapper.FindTransactionByIdAsync(transactionId, cancellationToken)
            ?? throw new KeyNotFoundException("Transaction not found.");

        if (transaction.SubmittedByUserId != userId)
        {
            throw new KeyNotFoundException("Transaction not found.");
        }

        if (transaction.TransactionStatus != TransactionStatus.PENDING_APPROVAL)
        {
            throw new InvalidOperationException("Only transactions pending approval can be approved.");
        }

<<<<<<< HEAD
        var verified = await reauthenticationControl.VerifyAndConsumeChallengeAsync(
            request.ReauthChallengeId,
            request.Password,
            request.AuthenticatorCode,
            expectedUserId: userId,
            expectedTransactionId: transactionId,
            expectedPurpose: ReauthPurpose.HIGH_RISK_TRANSACTION_APPROVAL);

        if (!verified)
        {
            await auditLogControl.AppendSafeAsync(
                AuditEventType.TRANSACTION_APPROVAL_ATTEMPTED,
                AuditSeverity.HIGH,
                "High-risk approval re-authentication failed; transaction rejected.",
                userId,
                "USER",
                AuditTargetType.TRANSACTION_RECORD,
                transactionId,
                null,
                cancellationToken);
=======
        await auditLogControl.AppendSafeAsync(
            AuditEventType.TRANSACTION_APPROVAL_ATTEMPTED,
            AuditSeverity.HIGH,
            "High-risk transaction approval attempted.",
            userId,
            "USER",
            AuditTargetType.TRANSACTION_RECORD,
            transactionId,
            new Dictionary<string, string?>
            {
                ["reauthChallengeId"] = request.ReauthChallengeId.ToString(),
            },
            cancellationToken);

        var verified = await reauthenticationControl.VerifyAndConsumeChallengeAsync(
            request.ReauthChallengeId,
            request.AuthenticatorCode);

        if (!verified)
        {
>>>>>>> origin/dev
            await RejectTransactionAsync(userId, transactionId, request.ReauthChallengeId, "Reauthentication failed.", cancellationToken);
            throw new InvalidOperationException("Reauthentication failed.");
        }

        var now = DateTimeOffset.UtcNow;
        var approval = new TransactionApproval
        {
            ApprovalId = Guid.NewGuid(),
            TransactionId = transactionId,
            ApprovedByUserId = userId,
            ReauthChallengeId = request.ReauthChallengeId,
            ApprovalStatus = ApprovalStatus.APPROVED,
            ApprovalSignatureHash = CreateApprovalSignature(userId, transactionId, now),
            ApprovedAt = now,
            ExpiresAt = now.AddMinutes(15),
            Remarks = request.Remarks
        };

        await approvalMapper.InsertApprovalAsync(approval, cancellationToken);
        await transactionMapper.UpdateTransactionStatusAsync(transactionId, TransactionStatus.APPROVED, cancellationToken);
<<<<<<< HEAD

        // FR-7.1: audit the approval; FR-5.2/FR-5.3: notify the owner in-app and by email
        await auditLogControl.AppendSafeAsync(
            AuditEventType.TRANSACTION_APPROVED,
            AuditSeverity.HIGH,
            "High-risk transaction approved after password + TOTP re-authentication.",
=======
        await auditLogControl.AppendSafeAsync(
            AuditEventType.TRANSACTION_APPROVED,
            AuditSeverity.LOW,
            "High-risk transaction approved.",
>>>>>>> origin/dev
            userId,
            "USER",
            AuditTargetType.TRANSACTION_RECORD,
            transactionId,
            new Dictionary<string, string?>
            {
<<<<<<< HEAD
                ["approvalSignatureHash"] = approval.ApprovalSignatureHash.ToLowerInvariant(),
            },
            cancellationToken);
        await notification.SendInAppNotificationAsync(
            userId,
            NotificationEventType.TRANSACTION_APPROVED,
            "High-risk transaction approved",
            $"Transaction {transactionId} was approved after re-authentication.",
            cancellationToken);
        await notification.SendEmailNotificationAsync(
            userId,
            NotificationEventType.TRANSACTION_APPROVED,
            "AegisVault: high-risk transaction approved",
            $"A high-risk transaction ({transactionId}) on your account was approved after password and authenticator re-verification. " +
            "If you did not approve this, secure your account immediately.",
=======
                ["approvalId"] = approval.ApprovalId.ToString(),
                ["approvalSignatureHash"] = approval.ApprovalSignatureHash,
            },
            cancellationToken);
        await auditLogControl.AppendSafeAsync(
            AuditEventType.TRANSACTION_STATUS_CHANGED,
            AuditSeverity.LOW,
            "Transaction status changed after approval.",
            userId,
            "USER",
            AuditTargetType.TRANSACTION_RECORD,
            transactionId,
            new Dictionary<string, string?> { ["status"] = TransactionStatus.APPROVED.ToString() },
>>>>>>> origin/dev
            cancellationToken);

        return new TransactionApprovalResponse(
            approval.ApprovalId,
            transactionId,
            approval.ApprovalStatus,
            approval.ApprovedAt,
            TransactionStatus.APPROVED);
    }

    public async Task<TransactionApprovalResponse> RejectTransactionAsync(
        Guid userId,
        Guid transactionId,
        RejectTransactionRequest request,
        CancellationToken cancellationToken)
    {
        var transaction = await transactionMapper.FindTransactionByIdAsync(transactionId, cancellationToken)
            ?? throw new KeyNotFoundException("Transaction not found.");

        if (transaction.SubmittedByUserId != userId)
        {
            throw new KeyNotFoundException("Transaction not found.");
        }

        if (transaction.TransactionStatus != TransactionStatus.PENDING_APPROVAL)
        {
            throw new InvalidOperationException("Only transactions pending approval can be rejected.");
        }

<<<<<<< HEAD
=======
        await auditLogControl.AppendSafeAsync(
            AuditEventType.TRANSACTION_APPROVAL_ATTEMPTED,
            AuditSeverity.MEDIUM,
            "High-risk transaction rejection attempted.",
            userId,
            "USER",
            AuditTargetType.TRANSACTION_RECORD,
            transactionId,
            new Dictionary<string, string?>
            {
                ["reauthChallengeId"] = request.ReauthChallengeId.ToString(),
            },
            cancellationToken);

>>>>>>> origin/dev
        var approval = await RejectTransactionAsync(
            userId,
            transactionId,
            request.ReauthChallengeId,
            request.Remarks ?? "Reauthentication cancelled.",
            cancellationToken);

        return new TransactionApprovalResponse(
            approval.ApprovalId,
            transactionId,
            approval.ApprovalStatus,
            approval.ApprovedAt,
            TransactionStatus.REJECTED);
    }

    private static string CreateApprovalSignature(Guid userId, Guid transactionId, DateTimeOffset approvedAt)
    {
        var payload = $"{userId:N}:{transactionId:N}:{approvedAt:O}";
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexString(hash);
    }

    private async Task<TransactionApproval> RejectTransactionAsync(
        Guid userId,
        Guid transactionId,
        Guid reauthChallengeId,
        string remarks,
        CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var approval = new TransactionApproval
        {
            ApprovalId = Guid.NewGuid(),
            TransactionId = transactionId,
            ApprovedByUserId = userId,
            ReauthChallengeId = reauthChallengeId,
            ApprovalStatus = ApprovalStatus.REJECTED,
            ApprovedAt = null,
            ExpiresAt = now,
            Remarks = remarks
        };

        await approvalMapper.InsertApprovalAsync(approval, cancellationToken);
        await transactionMapper.UpdateTransactionStatusAsync(transactionId, TransactionStatus.REJECTED, cancellationToken);
<<<<<<< HEAD

        await auditLogControl.AppendSafeAsync(
            AuditEventType.TRANSACTION_REJECTED,
            AuditSeverity.MEDIUM,
            $"High-risk transaction rejected: {remarks}",
=======
        await auditLogControl.AppendSafeAsync(
            AuditEventType.TRANSACTION_REJECTED,
            AuditSeverity.MEDIUM,
            "High-risk transaction rejected.",
>>>>>>> origin/dev
            userId,
            "USER",
            AuditTargetType.TRANSACTION_RECORD,
            transactionId,
<<<<<<< HEAD
            null,
            cancellationToken);

=======
            new Dictionary<string, string?>
            {
                ["approvalId"] = approval.ApprovalId.ToString(),
                ["remarksHash"] = AuditEventSafeAppender.Sha256Hex(remarks),
            },
            cancellationToken);
        await auditLogControl.AppendSafeAsync(
            AuditEventType.TRANSACTION_STATUS_CHANGED,
            AuditSeverity.MEDIUM,
            "Transaction status changed after rejection.",
            userId,
            "USER",
            AuditTargetType.TRANSACTION_RECORD,
            transactionId,
            new Dictionary<string, string?> { ["status"] = TransactionStatus.REJECTED.ToString() },
            cancellationToken);
>>>>>>> origin/dev
        return approval;
    }
}

public sealed record ApproveTransactionRequest(
    Guid ReauthChallengeId,
<<<<<<< HEAD
    string Password,
=======
>>>>>>> origin/dev
    string AuthenticatorCode,
    string? Remarks);

public sealed record RejectTransactionRequest(
    Guid ReauthChallengeId,
    string? Remarks);

public sealed record TransactionApprovalResponse(
    Guid ApprovalId,
    Guid TransactionId,
    ApprovalStatus ApprovalStatus,
    DateTimeOffset? ApprovedAt,
    TransactionStatus TransactionStatus);
