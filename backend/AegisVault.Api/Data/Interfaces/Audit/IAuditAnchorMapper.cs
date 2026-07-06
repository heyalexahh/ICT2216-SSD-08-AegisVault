using AegisVault.Api.Domain.Entities.Audit;

namespace AegisVault.Api.Data.Interfaces.Audit;

public interface iAuditAnchorMapper
{
    Task<AuditAnchor?> GetLatestAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<AuditAnchor>> GetForRangeAsync(long firstSequenceNo, long lastSequenceNo, CancellationToken cancellationToken);
    Task InsertAsync(AuditAnchor anchor, CancellationToken cancellationToken);
}
