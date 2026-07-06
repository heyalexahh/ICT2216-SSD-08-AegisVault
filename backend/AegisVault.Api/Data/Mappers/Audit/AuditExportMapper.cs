using AegisVault.Api.Data.Interfaces.Audit;
using AegisVault.Api.Data.UnitOfWork;
using AegisVault.Api.Domain.Entities.Audit;
using Microsoft.EntityFrameworkCore;

namespace AegisVault.Api.Data.Mappers.Audit;

<<<<<<< HEAD
public class AuditExportMapper : iAuditExportMapper
=======
public class AuditExportMapper : IAuditExportMapper
>>>>>>> origin/dev
{
    private readonly AuditDbContext db;

    public AuditExportMapper(AuditDbContext db)
    {
        this.db = db;
    }

    public async Task InsertAsync(AuditExport export, CancellationToken cancellationToken)
    {
        db.AuditExports.Add(export);
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task<AuditExport?> GetByIdAsync(Guid exportId, CancellationToken cancellationToken)
    {
        return db.AuditExports
            .AsNoTracking()
            .FirstOrDefaultAsync(export => export.ExportId == exportId, cancellationToken);
    }

    public async Task<IReadOnlyList<AuditExport>> GetForAuditorAsync(Guid auditorId, int page, int pageSize, CancellationToken cancellationToken)
    {
        var skip = Math.Max(0, page - 1) * pageSize;
        return await db.AuditExports
            .AsNoTracking()
            .Where(export => export.ExportedByAuditorId == auditorId)
            .OrderByDescending(export => export.CreatedAt)
            .Skip(skip)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
    }

    public async Task UpdateStatusAsync(Guid exportId, AuditExportStatus status, string? fileHash, DateTimeOffset? completedAt, DateTimeOffset? expiresAt, string? failureReason, CancellationToken cancellationToken)
    {
        var export = await db.AuditExports.FirstAsync(item => item.ExportId == exportId, cancellationToken);
        export.ExportStatus = status;
        if (!string.IsNullOrWhiteSpace(fileHash))
        {
            export.ExportFileHash = fileHash;
        }

        export.CompletedAt = completedAt;
        export.ExpiresAt = expiresAt;
        export.FailureReason = failureReason;
        await db.SaveChangesAsync(cancellationToken);
    }
}
