using System.Security.Cryptography;
using System.Text;
using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.App;
using AegisVault.Api.Domain.Interfaces;

namespace AegisVault.Api.Domain.Controls;

public class TransactionApprovalsControl
{
    private readonly ITransactionRecordMapper transactionMapper;
    private readonly ITransactionApprovalMapper approvalMapper;
    private readonly iReauthentication reauthenticationControl;

    public TransactionApprovalsControl(
        ITransactionRecordMapper transactionMapper,
        ITransactionApprovalMapper approvalMapper,
        iReauthentication reauthenticationControl)
    {
        this.transactionMapper = transactionMapper;
        this.approvalMapper = approvalMapper;
        this.reauthenticationControl = reauthenticationControl;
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

        var verified = await reauthenticationControl.VerifyAndConsumeChallengeAsync(
            request.ReauthChallengeId,
            request.AuthenticatorCode);

        if (!verified)
        {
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
        return approval;
    }
}

public sealed record ApproveTransactionRequest(
    Guid ReauthChallengeId,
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
