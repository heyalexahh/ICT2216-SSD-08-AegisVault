using AegisVault.Api.Domain.Entities.Audit;

namespace AegisVault.Api.Data.Interfaces.Audit;

public interface iAuditExportMapper
{
    Task InsertAsync(AuditExport export, CancellationToken cancellationToken);
    Task<AuditExport?> GetByIdAsync(Guid exportId, CancellationToken cancellationToken);
    Task<IReadOnlyList<AuditExport>> GetForAuditorAsync(Guid auditorId, int page, int pageSize, CancellationToken cancellationToken);
    Task UpdateStatusAsync(Guid exportId, AuditExportStatus status, string? fileHash, DateTimeOffset? completedAt, DateTimeOffset? expiresAt, string? failureReason, CancellationToken cancellationToken);
}
