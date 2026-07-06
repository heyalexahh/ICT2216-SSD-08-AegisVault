namespace AegisVault.Api.Domain.Controls;

// thrown when a per-user action limit is hit; controllers turn this into a 429
public sealed class RateLimitExceededException : Exception
{
    public RateLimitExceededException(string message) : base(message) { }
}
