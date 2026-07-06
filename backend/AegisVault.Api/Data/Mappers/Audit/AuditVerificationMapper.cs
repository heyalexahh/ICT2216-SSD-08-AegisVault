using AegisVault.Api.Data.Interfaces.Audit;
using AegisVault.Api.Data.UnitOfWork;
using AegisVault.Api.Domain.Entities.Audit;
using Microsoft.EntityFrameworkCore;

namespace AegisVault.Api.Data.Mappers.Audit;

<<<<<<< HEAD
public class AuditVerificationMapper : iAuditVerificationMapper
=======
public class AuditVerificationMapper : IAuditVerificationMapper
>>>>>>> origin/dev
{
    private readonly AuditDbContext db;

    public AuditVerificationMapper(AuditDbContext db)
    {
        this.db = db;
    }

    public async Task InsertAsync(AuditVerification verification, CancellationToken cancellationToken)
    {
        db.AuditVerifications.Add(verification);
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task<AuditVerification?> GetByIdAsync(Guid verificationId, CancellationToken cancellationToken)
    {
        return db.AuditVerifications
            .AsNoTracking()
            .FirstOrDefaultAsync(verification => verification.VerificationId == verificationId, cancellationToken);
    }

    public async Task UpdateResultAsync(Guid verificationId, AuditVerificationResult result, int checkedLogCount, long? failedSequenceNo, string? reportHash, string? remarks, DateTimeOffset completedAt, CancellationToken cancellationToken)
    {
        var verification = await db.AuditVerifications.FirstAsync(item => item.VerificationId == verificationId, cancellationToken);
        verification.VerificationResult = result;
        verification.CheckedLogCount = checkedLogCount;
        verification.FailedSequenceNo = failedSequenceNo;
        verification.ReportHash = reportHash;
        verification.Remarks = remarks;
        verification.CompletedAt = completedAt;
        await db.SaveChangesAsync(cancellationToken);
    }
}
