using AegisVault.Api.Domain.Entities.Audit;

namespace AegisVault.Api.Data.Interfaces.Audit;

public interface IAuditVerificationMapper
{
    Task InsertAsync(AuditVerification verification, CancellationToken cancellationToken);
    Task<AuditVerification?> GetByIdAsync(Guid verificationId, CancellationToken cancellationToken);
    Task UpdateResultAsync(Guid verificationId, AuditVerificationResult result, int checkedLogCount, long? failedSequenceNo, string? reportHash, string? remarks, DateTimeOffset completedAt, CancellationToken cancellationToken);
}
