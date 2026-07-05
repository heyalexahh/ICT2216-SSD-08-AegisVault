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
    public DbSet<AuditLogReview> AuditLogReviews => Set<AuditLogReview>();
    public DbSet<AuditExport> AuditExports => Set<AuditExport>();
    public DbSet<AuditVerification> AuditVerifications => Set<AuditVerification>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("audit");

        modelBuilder.HasPostgresEnum("audit", "event_type", new[]
        {
            "LOGIN_FAILURE",
            "LOGIN_SUCCESS",
            "ACCOUNT_LOCKOUT",
            "ACCOUNT_RECOVERY",
            "PASSWORD_CHANGED",
            "TOTP_REGENERATED",
            "SESSION_CREATED",
            "SESSION_REVOKED",
            "WALLET_CREATED",
            "WALLET_UPDATED",
            "WALLET_DEACTIVATED",
            "WALLET_VERIFIED",
            "TRUSTED_RECIPIENT_ADDED",
            "TRUSTED_RECIPIENT_UPDATED",
            "TRUSTED_RECIPIENT_REMOVED",
            "TRANSACTION_SUBMITTED",
            "TRANSACTION_STATUS_CHANGED",
            "RISK_EVALUATION_COMPLETED",
            "HIGH_RISK_TRANSACTION",
            "TRANSACTION_APPROVAL_ATTEMPTED",
            "TRANSACTION_APPROVED",
            "TRANSACTION_REJECTED",
            "RISK_PARAMETER_UPDATED",
            "AUDIT_LOG_VIEWED",
            "AUDIT_EXPORT_REQUESTED",
            "AUDIT_EXPORT_COMPLETED",
            "AUDIT_EXPORT_FAILED",
            "AUDIT_EXPORT_DOWNLOADED",
            "AUDIT_VERIFICATION_REQUESTED",
            "AUDIT_VERIFICATION_COMPLETED",
            "AUDIT_ANCHOR_CREATED"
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
            "READY",
            "FAILED",
            "EXPIRED"
        });

        modelBuilder.HasPostgresEnum("audit", "verification_result", new[]
        {
            "PENDING",
            "VALID",
            "INVALID_HASH",
            "INVALID_SIGNATURE",
            "BROKEN_PREVIOUS_HASH",
            "MISSING_SEQUENCE",
            "INVALID_ANCHOR",
            "INCOMPLETE_RANGE",
            "VERIFICATION_ERROR"
        });

        ConfigureAuditAnchor(modelBuilder);
        ConfigureAuditLog(modelBuilder);
        ConfigureAuditLogReview(modelBuilder);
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
            entity.Property(anchor => anchor.AnchorHeight).HasColumnName("anchor_height");
            entity.Property(anchor => anchor.AnchorTime).HasColumnName("anchor_time");
            entity.Property(anchor => anchor.FirstSequenceNo).HasColumnName("first_sequence_no");
            entity.Property(anchor => anchor.LastSequenceNo).HasColumnName("last_sequence_no");
            entity.Property(anchor => anchor.AuditTipHash).HasColumnName("audit_tip_hash").HasMaxLength(64).IsFixedLength();
            entity.Property(anchor => anchor.AnchorRootHash).HasColumnName("anchor_root_hash").HasMaxLength(64).IsFixedLength();
            entity.Property(anchor => anchor.AnchorHash).HasColumnName("anchor_hash").HasMaxLength(64).IsFixedLength();
            entity.Property(anchor => anchor.PrevAnchorHash).HasColumnName("prev_anchor_hash").HasMaxLength(64).IsFixedLength();
            entity.Property(anchor => anchor.PowNonce).HasColumnName("pow_nonce");
            entity.Property(anchor => anchor.DifficultyBits).HasColumnName("difficulty_bits");
            entity.Property(anchor => anchor.StartAuditLogId).HasColumnName("start_audit_log_id");
            entity.Property(anchor => anchor.EndAuditLogId).HasColumnName("end_audit_log_id");

            entity.HasIndex(anchor => anchor.AnchorHeight).IsUnique();
            entity.HasIndex(anchor => new { anchor.FirstSequenceNo, anchor.LastSequenceNo }).IsUnique();
            entity.HasIndex(anchor => anchor.AnchorHash).IsUnique();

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
            entity.Property(log => log.SequenceNo).HasColumnName("sequence_no");
            entity.Property(log => log.AnchorId).HasColumnName("anchor_id");
            entity.Property(log => log.ActorId).HasColumnName("actor_id");
            entity.Property(log => log.ActorRole).HasColumnName("actor_role").HasMaxLength(50);
            entity.Property(log => log.EventSummary).HasColumnName("event_description").HasMaxLength(500);
            entity.Property(log => log.EventType).HasColumnName("event_type").HasColumnType("audit.event_type").HasConversion<string>();
            entity.Property(log => log.Severity).HasColumnName("severity").HasColumnType("audit.severity").HasConversion<string>();
            entity.Property(log => log.TargetType).HasColumnName("target_type").HasColumnType("audit.target_type").HasConversion<string>();
            entity.Property(log => log.TargetId).HasColumnName("target_id");
            entity.Property(log => log.PayloadHash).HasColumnName("payload_hash").HasMaxLength(64).IsFixedLength();
            entity.Property(log => log.EntryHash).HasColumnName("current_hash").HasMaxLength(64).IsFixedLength();
            entity.Property(log => log.PreviousHash).HasColumnName("previous_hash").HasMaxLength(64).IsFixedLength();
            entity.Property(log => log.Ed25519Signature).HasColumnName("ed25519_signature");
            entity.Property(log => log.SigningKeyId).HasColumnName("signing_key_id").HasMaxLength(100);
            entity.Property(log => log.SourceIp).HasColumnName("source_ip");
            entity.Property(log => log.SourceIpHash).HasColumnName("source_ip_hash").HasMaxLength(64).IsFixedLength();
            entity.Property(log => log.UserAgentHash).HasColumnName("user_agent_hash").HasMaxLength(64).IsFixedLength();
            entity.Property(log => log.TimestampUtc).HasColumnName("timestamp");

            entity.HasIndex(log => log.SequenceNo).IsUnique();
            entity.HasIndex(log => log.EntryHash).IsUnique();
            entity.HasIndex(log => log.TimestampUtc);
            entity.HasIndex(log => log.ActorId);
            entity.HasIndex(log => log.EventType);
            entity.HasIndex(log => log.Severity);
            entity.HasIndex(log => log.TargetType);

            entity.HasOne(log => log.Anchor)
                .WithMany(anchor => anchor.AuditLogs)
                .HasForeignKey(log => log.AnchorId)
                .OnDelete(DeleteBehavior.SetNull);
        });
    }

    private static void ConfigureAuditLogReview(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AuditLogReview>(entity =>
        {
            entity.ToTable("audit_log_reviews", "audit");
            entity.HasKey(review => review.ReviewId);

            entity.Property(review => review.ReviewId).HasColumnName("review_id");
            entity.Property(review => review.AuditLogId).HasColumnName("audit_log_id");
            entity.Property(review => review.ReviewedByAuditorId).HasColumnName("reviewed_by_auditor_id");
            entity.Property(review => review.ReviewedAt).HasColumnName("reviewed_at");
            entity.Property(review => review.ReviewStatus).HasColumnName("review_status").HasMaxLength(50);
            entity.Property(review => review.Notes).HasColumnName("notes").HasMaxLength(500);

            entity.HasIndex(review => new { review.AuditLogId, review.ReviewedByAuditorId }).IsUnique();
            entity.HasIndex(review => review.ReviewedByAuditorId);

            entity.HasOne(review => review.AuditLog)
                .WithMany()
                .HasForeignKey(review => review.AuditLogId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureAuditExport(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AuditExport>(entity =>
        {
            entity.ToTable("audit_exports", "audit");
            entity.HasKey(export => export.ExportId);

            entity.Property(export => export.ExportId).HasColumnName("export_id");
            entity.Property(export => export.StartAuditLogId).HasColumnName("start_audit_log_id");
            entity.Property(export => export.EndAuditLogId).HasColumnName("end_audit_log_id");
            entity.Property(export => export.FirstSequenceNo).HasColumnName("first_sequence_no");
            entity.Property(export => export.LastSequenceNo).HasColumnName("last_sequence_no");
            entity.Property(export => export.ExportTime).HasColumnName("export_time");
            entity.Property(export => export.ExportedByAuditorId).HasColumnName("exported_by_auditor_id");
            entity.Property(export => export.FilterHash).HasColumnName("filter_hash").HasMaxLength(64).IsFixedLength();
            entity.Property(export => export.Purpose).HasColumnName("purpose").HasMaxLength(120);
            entity.Property(export => export.CaseRef).HasColumnName("case_ref").HasMaxLength(80);
            entity.Property(export => export.FilterJson).HasColumnName("filter_json").HasColumnType("jsonb");
            entity.Property(export => export.EntryCount).HasColumnName("entry_count");
            entity.Property(export => export.SignatureCount).HasColumnName("signature_count");
            entity.Property(export => export.AnchorCount).HasColumnName("anchor_count");
            entity.Property(export => export.ExportFileHash).HasColumnName("export_file_hash").HasMaxLength(64).IsFixedLength();
            entity.Property(export => export.ExportSignature).HasColumnName("export_signature").HasMaxLength(256);
            entity.Property(export => export.ExportFormat).HasColumnName("export_format").HasColumnType("audit.export_format").HasConversion<string>();
            entity.Property(export => export.ExportStatus).HasColumnName("export_status").HasColumnType("audit.export_status").HasConversion<string>();
            entity.Property(export => export.CreatedAt).HasColumnName("created_at");
            entity.Property(export => export.CompletedAt).HasColumnName("completed_at");
            entity.Property(export => export.ExpiresAt).HasColumnName("expires_at");
            entity.Property(export => export.FailureReason).HasColumnName("failure_reason").HasMaxLength(500);

            entity.HasIndex(export => export.ExportedByAuditorId);
            entity.HasIndex(export => export.ExportStatus);
            entity.HasIndex(export => new { export.FirstSequenceNo, export.LastSequenceNo });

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
            entity.Property(verification => verification.FirstSequenceNo).HasColumnName("first_sequence_no");
            entity.Property(verification => verification.LastSequenceNo).HasColumnName("last_sequence_no");
            entity.Property(verification => verification.VerificationTime).HasColumnName("verification_time");
            entity.Property(verification => verification.VerifiedByAuditorId).HasColumnName("verified_by_auditor_id");
            entity.Property(verification => verification.VerificationResult).HasColumnName("verification_result").HasColumnType("audit.verification_result").HasConversion<string>();
            entity.Property(verification => verification.CheckedLogCount).HasColumnName("checked_log_count");
            entity.Property(verification => verification.FailedSequenceNo).HasColumnName("failed_sequence_no");
            entity.Property(verification => verification.ReportHash).HasColumnName("report_hash").HasMaxLength(64).IsFixedLength();
            entity.Property(verification => verification.Remarks).HasColumnName("remarks").HasMaxLength(500);
            entity.Property(verification => verification.CreatedAt).HasColumnName("created_at");
            entity.Property(verification => verification.CompletedAt).HasColumnName("completed_at");

            entity.HasIndex(verification => verification.VerifiedByAuditorId);
            entity.HasIndex(verification => verification.VerificationResult);
            entity.HasIndex(verification => new { verification.FirstSequenceNo, verification.LastSequenceNo });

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
