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

    public UserAccount? User { get; set; }
}
