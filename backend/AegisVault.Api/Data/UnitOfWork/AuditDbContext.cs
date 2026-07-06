using AegisVault.Api.Domain.Entities.Audit;
using Microsoft.EntityFrameworkCore;

namespace AegisVault.Api.Data.UnitOfWork;

public class AuditDbContext : DbContext
{
    public AuditDbContext(DbContextOptions<AuditDbContext> options)
        : base(options)
    {
    }

    public DbSet<AuditAnchor> AuditAnchors => Set<AuditAnchor>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<AuditExport> AuditExports => Set<AuditExport>();
    public DbSet<AuditVerification> AuditVerifications => Set<AuditVerification>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("audit");

        modelBuilder.HasPostgresEnum("audit", "event_type", new[]
        {
            "LOGIN_FAILURE",
            "ACCOUNT_RECOVERY",
            "PASSWORD_CHANGED",
            "TOTP_REGENERATED",
            "TRUSTED_RECIPIENT_ADDED",
            "TRUSTED_RECIPIENT_REMOVED",
            "WALLET_VERIFIED",
            "TRANSACTION_SUBMITTED",
            "HIGH_RISK_TRANSACTION",
            "TRANSACTION_APPROVED",
            "RISK_PARAMETER_UPDATED"
        });

        modelBuilder.HasPostgresEnum("audit", "severity", new[]
        {
            "LOW",
            "MEDIUM",
            "HIGH",
            "CRITICAL"
        });

        modelBuilder.HasPostgresEnum("audit", "target_type", new[]
        {
            "USER_ACCOUNT",
            "WALLET_PROFILE",
            "TRUSTED_RECIPIENT",
            "TRANSACTION_RECORD",
            "RISK_PARAMETER",
            "AUDIT_LOG",
            "AUDIT_EXPORT",
            "AUDIT_CHAIN",
            "SESSION",
            "SYSTEM"
        });

        modelBuilder.HasPostgresEnum("audit", "export_format", new[]
        {
            "CSV",
            "JSON"
        });

        modelBuilder.HasPostgresEnum("audit", "export_status", new[]
        {
            "PENDING",
            "COMPLETED",
            "FAILED"
        });

        ConfigureAuditAnchor(modelBuilder);
        ConfigureAuditLog(modelBuilder);
        ConfigureAuditExport(modelBuilder);
        ConfigureAuditVerification(modelBuilder);
    }

    private static void ConfigureAuditAnchor(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AuditAnchor>(entity =>
        {
            entity.ToTable("audit_anchor", "audit");
            entity.HasKey(anchor => anchor.AnchorId);

            entity.Property(anchor => anchor.AnchorId).HasColumnName("anchor_id");
            entity.Property(anchor => anchor.AnchorTime).HasColumnName("anchor_time");
            entity.Property(anchor => anchor.AnchorRootHash).HasColumnName("anchor_root_hash").HasMaxLength(64).IsFixedLength();
            entity.Property(anchor => anchor.AnchorHash).HasColumnName("anchor_hash").HasMaxLength(64).IsFixedLength();
            entity.Property(anchor => anchor.PrevAnchorHash).HasColumnName("prev_anchor_hash").HasMaxLength(64).IsFixedLength();
            entity.Property(anchor => anchor.PowNonce).HasColumnName("pow_nonce");
            entity.Property(anchor => anchor.DifficultyBits).HasColumnName("difficulty_bits");
            entity.Property(anchor => anchor.StartAuditLogId).HasColumnName("start_audit_log_id");
            entity.Property(anchor => anchor.EndAuditLogId).HasColumnName("end_audit_log_id");

            entity.HasOne(anchor => anchor.StartAuditLog)
                .WithMany()
                .HasForeignKey(anchor => anchor.StartAuditLogId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(anchor => anchor.EndAuditLog)
                .WithMany()
                .HasForeignKey(anchor => anchor.EndAuditLogId)
                .OnDelete(DeleteBehavior.SetNull);
        });
    }

    private static void ConfigureAuditLog(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AuditLog>(entity =>
        {
            entity.ToTable("audit_log", "audit");
            entity.HasKey(log => log.AuditLogId);

            entity.Property(log => log.AuditLogId).HasColumnName("audit_log_id");
            entity.Property(log => log.AnchorId).HasColumnName("anchor_id");
            entity.Property(log => log.ActorId).HasColumnName("actor_id");
            entity.Property(log => log.ActorRole).HasColumnName("actor_role").HasMaxLength(50);
            entity.Property(log => log.EventDescription).HasColumnName("event_description").HasMaxLength(500);
            entity.Property(log => log.EventType).HasColumnName("event_type").HasColumnType("audit.event_type");
            entity.Property(log => log.Severity).HasColumnName("severity").HasColumnType("audit.severity");
            entity.Property(log => log.TargetType).HasColumnName("target_type").HasColumnType("audit.target_type");
            entity.Property(log => log.TargetId).HasColumnName("target_id");
            entity.Property(log => log.CurrentHash).HasColumnName("current_hash").HasMaxLength(64).IsFixedLength();
            entity.Property(log => log.PreviousHash).HasColumnName("previous_hash").HasMaxLength(64).IsFixedLength();
            entity.Property(log => log.Ed25519Signature).HasColumnName("ed25519_signature");
            entity.Property(log => log.SourceIp).HasColumnName("source_ip");
            entity.Property(log => log.Timestamp).HasColumnName("timestamp");

            entity.HasIndex(log => log.CurrentHash).IsUnique();

            entity.HasOne(log => log.Anchor)
                .WithMany(anchor => anchor.AuditLogs)
                .HasForeignKey(log => log.AnchorId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureAuditExport(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AuditExport>(entity =>
        {
            entity.ToTable("audit_export", "audit");
            entity.HasKey(export => export.ExportId);

            entity.Property(export => export.ExportId).HasColumnName("export_id");
            entity.Property(export => export.StartAuditLogId).HasColumnName("start_audit_log_id");
            entity.Property(export => export.EndAuditLogId).HasColumnName("end_audit_log_id");
            entity.Property(export => export.ExportTime).HasColumnName("export_time");
            entity.Property(export => export.ExportedByAuditorId).HasColumnName("exported_by_auditor_id");
            entity.Property(export => export.ExportFileHash).HasColumnName("export_file_hash").HasMaxLength(64).IsFixedLength();
            entity.Property(export => export.ExportFormat).HasColumnName("export_format").HasColumnType("audit.export_format");
            entity.Property(export => export.ExportStatus).HasColumnName("export_status").HasColumnType("audit.export_status");
            entity.Property(export => export.CreatedAt).HasColumnName("created_at");

            entity.HasOne(export => export.StartAuditLog)
                .WithMany()
                .HasForeignKey(export => export.StartAuditLogId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(export => export.EndAuditLog)
                .WithMany()
                .HasForeignKey(export => export.EndAuditLogId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureAuditVerification(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AuditVerification>(entity =>
        {
            entity.ToTable("audit_verification", "audit");
            entity.HasKey(verification => verification.VerificationId);

            entity.Property(verification => verification.VerificationId).HasColumnName("verification_id");
            entity.Property(verification => verification.StartAuditLogId).HasColumnName("start_audit_log_id");
            entity.Property(verification => verification.EndAuditLogId).HasColumnName("end_audit_log_id");
            entity.Property(verification => verification.VerificationTime).HasColumnName("verification_time");
            entity.Property(verification => verification.VerifiedByAuditorId).HasColumnName("verified_by_auditor_id");
            entity.Property(verification => verification.VerificationResult).HasColumnName("verification_result").HasMaxLength(50);
            entity.Property(verification => verification.CheckedLogCount).HasColumnName("checked_log_count");
            entity.Property(verification => verification.Remarks).HasColumnName("remarks").HasMaxLength(500);
            entity.Property(verification => verification.CreatedAt).HasColumnName("created_at");

            entity.HasOne(verification => verification.StartAuditLog)
                .WithMany()
                .HasForeignKey(verification => verification.StartAuditLogId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(verification => verification.EndAuditLog)
                .WithMany()
                .HasForeignKey(verification => verification.EndAuditLogId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
