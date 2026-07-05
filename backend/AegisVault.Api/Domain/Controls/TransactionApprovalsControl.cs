using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Domain.Controls;

public class TransactionApprovalsControl
{
    public Task<TransactionApprovalResponse> ApproveTransactionAsync(
        Guid userId,
        Guid transactionId,
        ApproveTransactionRequest request,
        CancellationToken cancellationToken)
    {
        var approval = new TransactionApprovalResponse(
            Guid.NewGuid(),
            transactionId,
            userId,
            ApprovalStatus.APPROVED,
            DateTimeOffset.UtcNow,
            request.Remarks);

        return Task.FromResult(approval);
    }
}
