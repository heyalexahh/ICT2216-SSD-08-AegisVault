namespace AegisVault.Api.Domain.Entities.App;

public class UserCredentials
{
    public Guid CredentialId { get; set; }
    public Guid UserId { get; set; }
    public string PasswordHash { get; set; } = string.Empty;
    public string? TotpSecretEncrypted { get; set; }
    public bool TotpEnabled { get; set; }
    public int FailedLoginCount { get; set; }
    public DateTimeOffset? LockedUntil { get; set; }
    public DateTimeOffset? PasswordChangedAt { get; set; }
    public DateTimeOffset? TotpRotatedAt { get; set; }
    // last TOTP step we accepted, so the same code can't be replayed inside its ~90s window
    public long? TotpLastStep { get; set; }

    public UserAccount? User { get; set; }
}
