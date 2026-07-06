namespace AegisVault.Api.Domain.Entities.App;

public class UserAccount
{
    public Guid UserId { get; set; }
    public string Email { get; set; } = string.Empty;
    public string? DisplayName { get; set; }
    public UserRole Role { get; set; }
    public AccountStatus AccountStatus { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? LastLoginAt { get; set; }

    public UserCredentials? Credentials { get; set; }
    public ICollection<UserSession> Sessions { get; set; } = new List<UserSession>();
    public ICollection<RecoveryCode> RecoveryCodes { get; set; } = new List<RecoveryCode>();
    public ICollection<RateLimitCounter> RateLimitCounters { get; set; } = new List<RateLimitCounter>();
    public ICollection<WalletProfile> WalletProfiles { get; set; } = new List<WalletProfile>();
    public ICollection<TrustedRecipient> TrustedRecipients { get; set; } = new List<TrustedRecipient>();
    public ICollection<UserRiskThreshold> RiskThresholds { get; set; } = new List<UserRiskThreshold>();
    public ICollection<ReauthenticationChallenge> ReauthenticationChallenges { get; set; } = new List<ReauthenticationChallenge>();
    public ICollection<Notification> Notifications { get; set; } = new List<Notification>();
}
