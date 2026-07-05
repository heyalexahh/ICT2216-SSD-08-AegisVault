using AegisVault.Api.Domain.Entities.App;
using Microsoft.EntityFrameworkCore;

namespace AegisVault.Api.Data.UnitOfWork;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    public DbSet<UserAccount> UserAccounts => Set<UserAccount>();
    public DbSet<UserCredentials> UserCredentials => Set<UserCredentials>();
    public DbSet<UserSession> UserSessions => Set<UserSession>();
    public DbSet<RecoveryCode> RecoveryCodes => Set<RecoveryCode>();
    public DbSet<RateLimitCounter> RateLimitCounters => Set<RateLimitCounter>();
    public DbSet<WalletProfile> WalletProfiles => Set<WalletProfile>();
    public DbSet<WalletVerificationChallenge> WalletVerificationChallenges => Set<WalletVerificationChallenge>();
    public DbSet<TrustedRecipient> TrustedRecipients => Set<TrustedRecipient>();
    public DbSet<SystemRiskParameter> SystemRiskParameters => Set<SystemRiskParameter>();
    public DbSet<UserRiskThreshold> UserRiskThresholds => Set<UserRiskThreshold>();
    public DbSet<BlockExplorerImport> BlockExplorerImports => Set<BlockExplorerImport>();
    public DbSet<TransactionRecord> TransactionRecords => Set<TransactionRecord>();
    public DbSet<RiskRuleDefinition> RiskRuleDefinitions => Set<RiskRuleDefinition>();
    public DbSet<RiskEvaluation> RiskEvaluations => Set<RiskEvaluation>();
    public DbSet<RiskEvaluationRuleResult> RiskEvaluationRuleResults => Set<RiskEvaluationRuleResult>();
    public DbSet<ReauthenticationChallenge> ReauthenticationChallenges => Set<ReauthenticationChallenge>();
    public DbSet<TransactionApproval> TransactionApprovals => Set<TransactionApproval>();
    public DbSet<Notification> Notifications => Set<Notification>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("users");
        ConfigureEnums(modelBuilder);
        ConfigureTables(modelBuilder);
    }

    private static void ConfigureEnums(ModelBuilder modelBuilder)
    {
        modelBuilder.HasPostgresEnum<UserRole>("users", "user_role");
        modelBuilder.HasPostgresEnum<AccountStatus>("users", "account_status");
        modelBuilder.HasPostgresEnum<ClientType>("users", "client_type");
        modelBuilder.HasPostgresEnum<RecoveryCodeType>("users", "recovery_code_type");
        modelBuilder.HasPostgresEnum<ReauthPurpose>("users", "reauth_purpose");
        modelBuilder.HasPostgresEnum<SeverityLevel>("users", "severity_level");
        modelBuilder.HasPostgresEnum<ChallengeStatus>("users", "challenge_status");
        modelBuilder.HasPostgresEnum<NotificationEventType>("users", "notification_event_type");
        modelBuilder.HasPostgresEnum<NotificationChannel>("users", "notification_channel");
        modelBuilder.HasPostgresEnum<DeliveryStatus>("users", "delivery_status");
        modelBuilder.HasPostgresEnum<ScopeType>("users", "scope_type");
        modelBuilder.HasPostgresEnum<ActionType>("users", "action_type");
        modelBuilder.HasPostgresEnum<RiskParameterDataType>("users", "risk_parameter_data_type");
        modelBuilder.HasPostgresEnum<NetworkType>("users", "network_type");
        modelBuilder.HasPostgresEnum<RecipientStatus>("users", "recipient_status");
        modelBuilder.HasPostgresEnum<WalletOwnershipStatus>("users", "wallet_ownership_status");
        modelBuilder.HasPostgresEnum<ImportStatus>("users", "import_status");
        modelBuilder.HasPostgresEnum<TransactionSourceType>("users", "transaction_source_type");
        modelBuilder.HasPostgresEnum<TransactionStatus>("users", "transaction_status");
        modelBuilder.HasPostgresEnum<RiskLevel>("users", "risk_level");
        modelBuilder.HasPostgresEnum<ApprovalStatus>("users", "approval_status");
    }

    private static void ConfigureTables(ModelBuilder modelBuilder)
    {
        ConfigureUserAccount(modelBuilder);
        ConfigureUserCredentials(modelBuilder);
        ConfigureUserSession(modelBuilder);
        ConfigureRecoveryCode(modelBuilder);
        ConfigureRateLimitCounter(modelBuilder);
        ConfigureWalletProfile(modelBuilder);
        ConfigureWalletVerificationChallenge(modelBuilder);
        ConfigureTrustedRecipient(modelBuilder);
        ConfigureSystemRiskParameter(modelBuilder);
        ConfigureUserRiskThreshold(modelBuilder);
        ConfigureBlockExplorerImport(modelBuilder);
        ConfigureTransactionRecord(modelBuilder);
        ConfigureRiskRuleDefinition(modelBuilder);
        ConfigureRiskEvaluation(modelBuilder);
        ConfigureRiskEvaluationRuleResult(modelBuilder);
        ConfigureReauthenticationChallenge(modelBuilder);
        ConfigureTransactionApproval(modelBuilder);
        ConfigureNotification(modelBuilder);
    }

    private static void ConfigureUserAccount(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<UserAccount>(entity =>
        {
            entity.ToTable("user_account", "users");
            entity.HasKey(user => user.UserId);
            entity.Property(user => user.UserId).HasColumnName("user_id");
            entity.Property(user => user.Email).HasColumnName("email").HasMaxLength(255);
            entity.Property(user => user.DisplayName).HasColumnName("display_name").HasMaxLength(255);
            entity.Property(user => user.Role).HasColumnName("role").HasColumnType("users.user_role");
            entity.Property(user => user.AccountStatus).HasColumnName("account_status").HasColumnType("users.account_status");
            entity.Property(user => user.CreatedAt).HasColumnName("created_at");
            entity.Property(user => user.UpdatedAt).HasColumnName("updated_at");
            entity.Property(user => user.LastLoginAt).HasColumnName("last_login_at");
            entity.HasIndex(user => user.Email).IsUnique();
        });
    }

    private static void ConfigureUserCredentials(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<UserCredentials>(entity =>
        {
            entity.ToTable("user_credentials", "users");
            entity.HasKey(credentials => credentials.CredentialId);
            entity.Property(credentials => credentials.CredentialId).HasColumnName("credential_id");
            entity.Property(credentials => credentials.UserId).HasColumnName("user_id");
            entity.Property(credentials => credentials.PasswordHash).HasColumnName("password_hash").HasMaxLength(255);
            entity.Property(credentials => credentials.TotpSecretEncrypted).HasColumnName("totp_secret_encrypted").HasMaxLength(255);
            entity.Property(credentials => credentials.TotpEnabled).HasColumnName("totp_enabled");
            entity.Property(credentials => credentials.FailedLoginCount).HasColumnName("failed_login_count");
            entity.Property(credentials => credentials.LockedUntil).HasColumnName("locked_until");
            entity.Property(credentials => credentials.PasswordChangedAt).HasColumnName("password_changed_at");
            entity.Property(credentials => credentials.TotpRotatedAt).HasColumnName("totp_rotated_at");
            entity.HasIndex(credentials => credentials.UserId).IsUnique();
            entity.HasOne(credentials => credentials.User)
                .WithOne(user => user.Credentials)
                .HasForeignKey<UserCredentials>(credentials => credentials.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigureUserSession(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<UserSession>(entity =>
        {
            entity.ToTable("user_sessions", "users");
            entity.HasKey(session => session.SessionId);
            entity.Property(session => session.SessionId).HasColumnName("session_id");
            entity.Property(session => session.UserId).HasColumnName("user_id");
            entity.Property(session => session.JwtId).HasColumnName("jwt_id").HasMaxLength(255);
            entity.Property(session => session.TokenHash).HasColumnName("token_hash").HasMaxLength(255);
            entity.Property(session => session.ClientType).HasColumnName("client_type").HasColumnType("users.client_type");
            entity.Property(session => session.IpAddress).HasColumnName("ip_address");
            entity.Property(session => session.UserAgent).HasColumnName("user_agent").HasMaxLength(500);
            entity.Property(session => session.IssuedAt).HasColumnName("issued_at");
            entity.Property(session => session.ExpiresAt).HasColumnName("expires_at");
            entity.Property(session => session.RevokedAt).HasColumnName("revoked_at");
            entity.Property(session => session.LastReauthAt).HasColumnName("last_reauth_at");
            entity.HasOne(session => session.User).WithMany(user => user.Sessions).HasForeignKey(session => session.UserId).OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigureRecoveryCode(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<RecoveryCode>(entity =>
        {
            entity.ToTable("recovery_codes", "users");
            entity.HasKey(code => code.RecoveryCodeId);
            entity.Property(code => code.RecoveryCodeId).HasColumnName("recovery_code_id");
            entity.Property(code => code.UserId).HasColumnName("user_id");
            entity.Property(code => code.CodeType).HasColumnName("code_type").HasColumnType("users.recovery_code_type");
            entity.Property(code => code.CodeHash).HasColumnName("code_hash").HasMaxLength(255);
            entity.Property(code => code.ExpiresAt).HasColumnName("expires_at");
            entity.Property(code => code.ConsumedAt).HasColumnName("consumed_at");
            entity.Property(code => code.CreatedAt).HasColumnName("created_at");
            entity.HasOne(code => code.User).WithMany(user => user.RecoveryCodes).HasForeignKey(code => code.UserId).OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigureRateLimitCounter(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<RateLimitCounter>(entity =>
        {
            entity.ToTable("rate_limit_counters", "users");
            entity.HasKey(counter => counter.RateLimitCounterId);
            entity.Property(counter => counter.RateLimitCounterId).HasColumnName("rate_limit_counter_id");
            entity.Property(counter => counter.UserId).HasColumnName("user_id");
            entity.Property(counter => counter.ScopeType).HasColumnName("scope_type").HasColumnType("users.scope_type");
            entity.Property(counter => counter.ScopeKey).HasColumnName("scope_key").HasMaxLength(255);
            entity.Property(counter => counter.ActionType).HasColumnName("action_type").HasColumnType("users.action_type");
            entity.Property(counter => counter.AttemptCount).HasColumnName("attempt_count");
            entity.Property(counter => counter.WindowStartAt).HasColumnName("window_start_at");
            entity.Property(counter => counter.ExpiresAt).HasColumnName("expires_at");
            entity.Property(counter => counter.LastAttemptAt).HasColumnName("last_attempt_at");
            entity.HasOne(counter => counter.User).WithMany(user => user.RateLimitCounters).HasForeignKey(counter => counter.UserId).OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigureWalletProfile(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<WalletProfile>(entity =>
        {
            entity.ToTable("wallet_profiles", "users");
            entity.HasKey(wallet => wallet.WalletProfileId);
            entity.Property(wallet => wallet.WalletProfileId).HasColumnName("wallet_profile_id");
            entity.Property(wallet => wallet.UserId).HasColumnName("user_id");
            entity.Property(wallet => wallet.WalletLabel).HasColumnName("wallet_label").HasMaxLength(255);
            entity.Property(wallet => wallet.WalletAddress).HasColumnName("wallet_address").HasMaxLength(255);
            entity.Property(wallet => wallet.NetworkType).HasColumnName("network_type").HasColumnType("users.network_type");
            entity.Property(wallet => wallet.Metadata).HasColumnName("metadata").HasColumnType("jsonb");
            entity.Property(wallet => wallet.OwnershipStatus).HasColumnName("ownership_status").HasColumnType("users.wallet_ownership_status");
            entity.Property(wallet => wallet.IsActive).HasColumnName("is_active");
            entity.Property(wallet => wallet.CreatedAt).HasColumnName("created_at");
            entity.Property(wallet => wallet.UpdatedAt).HasColumnName("updated_at");
            entity.Property(wallet => wallet.DeactivatedAt).HasColumnName("deactivated_at");
            entity.HasOne(wallet => wallet.User).WithMany(user => user.WalletProfiles).HasForeignKey(wallet => wallet.UserId).OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigureWalletVerificationChallenge(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<WalletVerificationChallenge>(entity =>
        {
            entity.ToTable("wallet_verification_challenges", "users");
            entity.HasKey(challenge => challenge.ChallengeId);
            entity.Property(challenge => challenge.ChallengeId).HasColumnName("challenge_id");
            entity.Property(challenge => challenge.WalletProfileId).HasColumnName("wallet_profile_id");
            entity.Property(challenge => challenge.ChallengeNonceHash).HasColumnName("challenge_nonce_hash").HasMaxLength(255);
            entity.Property(challenge => challenge.SignedMessageHash).HasColumnName("signed_message_hash").HasMaxLength(255);
            entity.Property(challenge => challenge.Signature).HasColumnName("signature").HasMaxLength(500);
            entity.Property(challenge => challenge.RecoveredAddress).HasColumnName("recovered_address").HasMaxLength(255);
            entity.Property(challenge => challenge.Status).HasColumnName("status").HasColumnType("users.challenge_status");
            entity.Property(challenge => challenge.IssuedAt).HasColumnName("issued_at");
            entity.Property(challenge => challenge.ExpiresAt).HasColumnName("expires_at");
            entity.Property(challenge => challenge.VerifiedAt).HasColumnName("verified_at");
            entity.HasOne(challenge => challenge.WalletProfile).WithMany(wallet => wallet.VerificationChallenges).HasForeignKey(challenge => challenge.WalletProfileId).OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigureTrustedRecipient(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<TrustedRecipient>(entity =>
        {
            entity.ToTable("trusted_recipients", "users");
            entity.HasKey(recipient => recipient.TrustedRecipientId);
            entity.Property(recipient => recipient.TrustedRecipientId).HasColumnName("trusted_recipient_id");
            entity.Property(recipient => recipient.UserId).HasColumnName("user_id");
            entity.Property(recipient => recipient.RecipientLabel).HasColumnName("recipient_label").HasMaxLength(255);
            entity.Property(recipient => recipient.RecipientAddress).HasColumnName("recipient_address").HasMaxLength(255);
            entity.Property(recipient => recipient.NetworkType).HasColumnName("network_type").HasColumnType("users.network_type");
            entity.Property(recipient => recipient.Remarks).HasColumnName("remarks");
            entity.Property(recipient => recipient.Status).HasColumnName("status").HasColumnType("users.recipient_status");
            entity.Property(recipient => recipient.CreatedAt).HasColumnName("created_at");
            entity.Property(recipient => recipient.UpdatedAt).HasColumnName("updated_at");
            entity.Property(recipient => recipient.RemovedAt).HasColumnName("removed_at");
            entity.HasOne(recipient => recipient.User).WithMany(user => user.TrustedRecipients).HasForeignKey(recipient => recipient.UserId).OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigureSystemRiskParameter(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<SystemRiskParameter>(entity =>
        {
            entity.ToTable("system_risk_parameters", "users");
            entity.HasKey(parameter => parameter.ParameterId);
            entity.Property(parameter => parameter.ParameterId).HasColumnName("parameter_id");
            entity.Property(parameter => parameter.ParameterCode).HasColumnName("parameter_code").HasMaxLength(100);
            entity.Property(parameter => parameter.ParameterName).HasColumnName("parameter_name").HasMaxLength(255);
            entity.Property(parameter => parameter.DefaultValue).HasColumnName("default_value").HasMaxLength(255);
            entity.Property(parameter => parameter.MinValue).HasColumnName("min_value").HasMaxLength(255);
            entity.Property(parameter => parameter.MaxValue).HasColumnName("max_value").HasMaxLength(255);
            entity.Property(parameter => parameter.DataType).HasColumnName("data_type").HasColumnType("users.risk_parameter_data_type");
            entity.Property(parameter => parameter.UpdatedByAdminId).HasColumnName("updated_by_admin_id");
            entity.Property(parameter => parameter.UpdatedAt).HasColumnName("updated_at");
            entity.HasIndex(parameter => parameter.ParameterCode).IsUnique();
            entity.HasOne(parameter => parameter.UpdatedByAdmin).WithMany().HasForeignKey(parameter => parameter.UpdatedByAdminId).OnDelete(DeleteBehavior.SetNull);
        });
    }

    private static void ConfigureUserRiskThreshold(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<UserRiskThreshold>(entity =>
        {
            entity.ToTable("user_risk_thresholds", "users");
            entity.HasKey(threshold => threshold.ThresholdId);
            entity.Property(threshold => threshold.ThresholdId).HasColumnName("threshold_id");
            entity.Property(threshold => threshold.UserId).HasColumnName("user_id");
            entity.Property(threshold => threshold.ParameterId).HasColumnName("parameter_id");
            entity.Property(threshold => threshold.ThresholdValue).HasColumnName("threshold_value").HasMaxLength(255);
            entity.Property(threshold => threshold.CreatedAt).HasColumnName("created_at");
            entity.Property(threshold => threshold.UpdatedAt).HasColumnName("updated_at");
            entity.HasIndex(threshold => new { threshold.UserId, threshold.ParameterId }).IsUnique();
            entity.HasOne(threshold => threshold.User).WithMany(user => user.RiskThresholds).HasForeignKey(threshold => threshold.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(threshold => threshold.Parameter).WithMany(parameter => parameter.UserRiskThresholds).HasForeignKey(threshold => threshold.ParameterId).OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigureBlockExplorerImport(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<BlockExplorerImport>(entity =>
        {
            entity.ToTable("block_explorer_import", "users");
            entity.HasKey(import => import.ImportBatchId);
            entity.Property(import => import.ImportBatchId).HasColumnName("import_batch_id");
            entity.Property(import => import.WalletProfileId).HasColumnName("wallet_profile_id");
            entity.Property(import => import.InitiatedByUserId).HasColumnName("initiated_by_user_id");
            entity.Property(import => import.ProviderName).HasColumnName("provider_name").HasMaxLength(255);
            entity.Property(import => import.ImportStatus).HasColumnName("import_status").HasColumnType("users.import_status");
            entity.Property(import => import.ImportedCount).HasColumnName("imported_count");
            entity.Property(import => import.StartedAt).HasColumnName("started_at");
            entity.Property(import => import.CompletedAt).HasColumnName("completed_at");
            entity.HasOne(import => import.WalletProfile).WithMany(wallet => wallet.BlockExplorerImports).HasForeignKey(import => import.WalletProfileId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(import => import.InitiatedByUser).WithMany().HasForeignKey(import => import.InitiatedByUserId).OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureTransactionRecord(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<TransactionRecord>(entity =>
        {
            entity.ToTable("transaction_records", "users");
            entity.HasKey(transaction => transaction.TransactionId);
            entity.Property(transaction => transaction.TransactionId).HasColumnName("transaction_id");
            entity.Property(transaction => transaction.WalletProfileId).HasColumnName("wallet_profile_id");
            entity.Property(transaction => transaction.SubmittedByUserId).HasColumnName("submitted_by_user_id");
            entity.Property(transaction => transaction.ImportBatchId).HasColumnName("import_batch_id");
            entity.Property(transaction => transaction.Amount).HasColumnName("amount").HasPrecision(20, 8);
            entity.Property(transaction => transaction.NetworkType).HasColumnName("network_type").HasColumnType("users.network_type");
            entity.Property(transaction => transaction.TransactionHash).HasColumnName("transaction_hash").HasMaxLength(255);
            entity.Property(transaction => transaction.TransactionTimestamp).HasColumnName("transaction_timestamp");
            entity.Property(transaction => transaction.SourceType).HasColumnName("source_type").HasColumnType("users.transaction_source_type");
            entity.Property(transaction => transaction.TransactionStatus).HasColumnName("transaction_status").HasColumnType("users.transaction_status");
            entity.Property(transaction => transaction.CreatedAt).HasColumnName("created_at");
            entity.Property(transaction => transaction.UpdatedAt).HasColumnName("updated_at");
            entity.HasIndex(transaction => transaction.TransactionHash).IsUnique();
            entity.HasOne(transaction => transaction.WalletProfile).WithMany(wallet => wallet.TransactionRecords).HasForeignKey(transaction => transaction.WalletProfileId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(transaction => transaction.SubmittedByUser).WithMany().HasForeignKey(transaction => transaction.SubmittedByUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(transaction => transaction.ImportBatch).WithMany(import => import.TransactionRecords).HasForeignKey(transaction => transaction.ImportBatchId).OnDelete(DeleteBehavior.SetNull);
        });
    }

    private static void ConfigureRiskRuleDefinition(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<RiskRuleDefinition>(entity =>
        {
            entity.ToTable("risk_rule_definitions", "users");
            entity.HasKey(rule => rule.RiskRuleId);
            entity.Property(rule => rule.RiskRuleId).HasColumnName("risk_rule_id");
            entity.Property(rule => rule.RuleCode).HasColumnName("rule_code").HasMaxLength(100);
            entity.Property(rule => rule.RuleName).HasColumnName("rule_name").HasMaxLength(255);
            entity.Property(rule => rule.RuleDescription).HasColumnName("rule_description");
            entity.Property(rule => rule.DefaultSeverity).HasColumnName("default_severity").HasColumnType("users.severity_level");
            entity.Property(rule => rule.IsEnabled).HasColumnName("is_enabled");
            entity.Property(rule => rule.CreatedAt).HasColumnName("created_at");
            entity.Property(rule => rule.UpdatedAt).HasColumnName("updated_at");
            entity.HasIndex(rule => rule.RuleCode).IsUnique();
        });
    }

    private static void ConfigureRiskEvaluation(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<RiskEvaluation>(entity =>
        {
            entity.ToTable("risk_evaluation", "users");
            entity.HasKey(evaluation => evaluation.RiskEvaluationId);
            entity.Property(evaluation => evaluation.RiskEvaluationId).HasColumnName("risk_evaluation_id");
            entity.Property(evaluation => evaluation.TransactionId).HasColumnName("transaction_id");
            entity.Property(evaluation => evaluation.RiskLevel).HasColumnName("risk_level").HasColumnType("users.risk_level");
            entity.Property(evaluation => evaluation.RiskScore).HasColumnName("risk_score").HasPrecision(10, 2);
            entity.Property(evaluation => evaluation.RuleVersion).HasColumnName("rule_version").HasMaxLength(100);
            entity.Property(evaluation => evaluation.ReasonSummary).HasColumnName("reason_summary");
            entity.Property(evaluation => evaluation.ThresholdSnapshot).HasColumnName("threshold_snapshot").HasColumnType("jsonb");
            entity.Property(evaluation => evaluation.IsCurrent).HasColumnName("is_current");
            entity.Property(evaluation => evaluation.EvaluatedAt).HasColumnName("evaluated_at");
            entity.HasOne(evaluation => evaluation.Transaction).WithMany(transaction => transaction.RiskEvaluations).HasForeignKey(evaluation => evaluation.TransactionId).OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigureRiskEvaluationRuleResult(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<RiskEvaluationRuleResult>(entity =>
        {
            entity.ToTable("risk_evaluation_rule_results", "users");
            entity.HasKey(result => result.RuleResultId);
            entity.Property(result => result.RuleResultId).HasColumnName("rule_result_id");
            entity.Property(result => result.RiskEvaluationId).HasColumnName("risk_evaluation_id");
            entity.Property(result => result.RiskRuleId).HasColumnName("risk_rule_id");
            entity.Property(result => result.Matched).HasColumnName("matched");
            entity.Property(result => result.ScoreContribution).HasColumnName("score_contribution").HasPrecision(10, 2);
            entity.Property(result => result.Reason).HasColumnName("reason");
            entity.HasOne(result => result.RiskEvaluation).WithMany(evaluation => evaluation.RuleResults).HasForeignKey(result => result.RiskEvaluationId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(result => result.RiskRule).WithMany(rule => rule.RuleResults).HasForeignKey(result => result.RiskRuleId).OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigureReauthenticationChallenge(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ReauthenticationChallenge>(entity =>
        {
            entity.ToTable("reauthentication_challenges", "users");
            entity.HasKey(challenge => challenge.ReauthChallengeId);
            entity.Property(challenge => challenge.ReauthChallengeId).HasColumnName("reauth_challenge_id");
            entity.Property(challenge => challenge.UserId).HasColumnName("user_id");
            entity.Property(challenge => challenge.TransactionId).HasColumnName("transaction_id");
            entity.Property(challenge => challenge.ChallengeTokenHash).HasColumnName("challenge_token_hash").HasMaxLength(255);
            entity.Property(challenge => challenge.Purpose).HasColumnName("purpose").HasColumnType("users.reauth_purpose");
            entity.Property(challenge => challenge.Status).HasColumnName("status").HasColumnType("users.challenge_status");
            entity.Property(challenge => challenge.ExpiresAt).HasColumnName("expires_at");
            entity.Property(challenge => challenge.ConsumedAt).HasColumnName("consumed_at");
            entity.Property(challenge => challenge.CreatedAt).HasColumnName("created_at");
            entity.HasOne(challenge => challenge.User).WithMany(user => user.ReauthenticationChallenges).HasForeignKey(challenge => challenge.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(challenge => challenge.Transaction).WithMany(transaction => transaction.ReauthenticationChallenges).HasForeignKey(challenge => challenge.TransactionId).OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigureTransactionApproval(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<TransactionApproval>(entity =>
        {
            entity.ToTable("transaction_approvals", "users");
            entity.HasKey(approval => approval.ApprovalId);
            entity.Property(approval => approval.ApprovalId).HasColumnName("approval_id");
            entity.Property(approval => approval.TransactionId).HasColumnName("transaction_id");
            entity.Property(approval => approval.ApprovedByUserId).HasColumnName("approved_by_user_id");
            entity.Property(approval => approval.ReauthChallengeId).HasColumnName("reauth_challenge_id");
            entity.Property(approval => approval.ApprovalStatus).HasColumnName("approval_status").HasColumnType("users.approval_status");
            entity.Property(approval => approval.ApprovalSignatureHash).HasColumnName("approval_signature_hash").HasMaxLength(255);
            entity.Property(approval => approval.ApprovedAt).HasColumnName("approved_at");
            entity.Property(approval => approval.ExpiresAt).HasColumnName("expires_at");
            entity.Property(approval => approval.Remarks).HasColumnName("remarks");
            entity.HasOne(approval => approval.Transaction).WithMany(transaction => transaction.TransactionApprovals).HasForeignKey(approval => approval.TransactionId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(approval => approval.ApprovedByUser).WithMany().HasForeignKey(approval => approval.ApprovedByUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(approval => approval.ReauthChallenge).WithMany(challenge => challenge.TransactionApprovals).HasForeignKey(approval => approval.ReauthChallengeId).OnDelete(DeleteBehavior.SetNull);
        });
    }

    private static void ConfigureNotification(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Notification>(entity =>
        {
            entity.ToTable("notifications", "users");
            entity.HasKey(notification => notification.NotificationId);
            entity.Property(notification => notification.NotificationId).HasColumnName("notification_id");
            entity.Property(notification => notification.UserId).HasColumnName("user_id");
            entity.Property(notification => notification.RelatedTransactionId).HasColumnName("related_transaction_id");
            entity.Property(notification => notification.RelatedWalletProfileId).HasColumnName("related_wallet_profile_id");
            entity.Property(notification => notification.EventType).HasColumnName("event_type").HasColumnType("users.notification_event_type");
            entity.Property(notification => notification.Channel).HasColumnName("channel").HasColumnType("users.notification_channel");
            entity.Property(notification => notification.Title).HasColumnName("title").HasMaxLength(255);
            entity.Property(notification => notification.MaskedMessage).HasColumnName("masked_message");
            entity.Property(notification => notification.DeliveryStatus).HasColumnName("delivery_status").HasColumnType("users.delivery_status");
            entity.Property(notification => notification.RetryCount).HasColumnName("retry_count");
            entity.Property(notification => notification.CreatedAt).HasColumnName("created_at");
            entity.Property(notification => notification.SentAt).HasColumnName("sent_at");
            entity.Property(notification => notification.FailedAt).HasColumnName("failed_at");
            entity.Property(notification => notification.ReadAt).HasColumnName("read_at");
            entity.HasOne(notification => notification.User).WithMany(user => user.Notifications).HasForeignKey(notification => notification.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(notification => notification.RelatedTransaction).WithMany(transaction => transaction.Notifications).HasForeignKey(notification => notification.RelatedTransactionId).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(notification => notification.RelatedWalletProfile).WithMany(wallet => wallet.Notifications).HasForeignKey(notification => notification.RelatedWalletProfileId).OnDelete(DeleteBehavior.SetNull);
        });
    }
}
