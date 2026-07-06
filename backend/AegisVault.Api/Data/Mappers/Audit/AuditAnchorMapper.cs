using AegisVault.Api.Data.Interfaces.Audit;
using AegisVault.Api.Data.UnitOfWork;
using AegisVault.Api.Domain.Entities.Audit;
using Microsoft.EntityFrameworkCore;

namespace AegisVault.Api.Data.Mappers.Audit;

<<<<<<< HEAD
public class AuditAnchorMapper : iAuditAnchorMapper
=======
public class AuditAnchorMapper : IAuditAnchorMapper
>>>>>>> origin/dev
{
    private readonly AuditDbContext db;

    public AuditAnchorMapper(AuditDbContext db)
    {
        this.db = db;
    }

    public Task<AuditAnchor?> GetLatestAsync(CancellationToken cancellationToken)
    {
        return db.AuditAnchors
            .AsNoTracking()
            .OrderByDescending(anchor => anchor.AnchorHeight)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AuditAnchor>> GetForRangeAsync(long firstSequenceNo, long lastSequenceNo, CancellationToken cancellationToken)
    {
        return await db.AuditAnchors
            .AsNoTracking()
            .Where(anchor => anchor.LastSequenceNo >= firstSequenceNo && anchor.FirstSequenceNo <= lastSequenceNo)
            .OrderBy(anchor => anchor.AnchorHeight)
            .ToListAsync(cancellationToken);
    }

    public async Task InsertAsync(AuditAnchor anchor, CancellationToken cancellationToken)
    {
        db.AuditAnchors.Add(anchor);
        await db.SaveChangesAsync(cancellationToken);
    }
}
