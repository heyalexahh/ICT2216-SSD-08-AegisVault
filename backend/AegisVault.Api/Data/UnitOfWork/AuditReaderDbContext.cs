using Microsoft.EntityFrameworkCore;

namespace AegisVault.Api.Data.UnitOfWork;

// SFR-7.7: auditor-facing reads go through the audit_reader (SELECT-only) database role.
// Same model as AuditDbContext; only the connection/credentials differ.
public sealed class AuditReaderDbContext : AuditDbContext
{
    public AuditReaderDbContext(DbContextOptions<AuditReaderDbContext> options)
        : base(options)
    {
    }
}