using System.Net;

namespace AegisVault.Api.Domain.Entities.App;

public class UserSession
{
    public Guid SessionId { get; set; }
    public Guid UserId { get; set; }
    public string? JwtId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public ClientType ClientType { get; set; }
    public IPAddress? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public DateTimeOffset IssuedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
    public DateTimeOffset? LastReauthAt { get; set; }

    public UserAccount? User { get; set; }
}
