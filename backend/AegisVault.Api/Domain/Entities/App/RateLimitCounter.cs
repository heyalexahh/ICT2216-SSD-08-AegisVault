namespace AegisVault.Api.Domain.Entities.App;

public class RateLimitCounter
{
    public Guid RateLimitCounterId { get; set; }
    public Guid? UserId { get; set; }
    public ScopeType ScopeType { get; set; }
    public string? ScopeKey { get; set; }
    public ActionType ActionType { get; set; }
    public int AttemptCount { get; set; }
    public DateTimeOffset WindowStartAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? LastAttemptAt { get; set; }

    public UserAccount? User { get; set; }
}
