using AegisVault.Api.Data.Interfaces.App;

namespace AegisVault.Api.Domain.Services;

// FSR-4.2: scheduled removal of expired/revoked session rows. Runs on an interval; the
// per-request check in OnTokenValidated is what actually enforces expiry, this just stops
// the table growing without bound.
public sealed class SessionCleanupService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<SessionCleanupService> _logger;
    private readonly TimeSpan _interval;

    public SessionCleanupService(IServiceScopeFactory scopeFactory, IConfiguration configuration, ILogger<SessionCleanupService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        var minutes = int.TryParse(configuration["Security:Session:CleanupIntervalMinutes"], out var m) && m > 0 ? m : 30;
        _interval = TimeSpan.FromMinutes(minutes);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var mapper = scope.ServiceProvider.GetRequiredService<iSessionMapper>();
                var removed = await mapper.DeleteExpiredAsync(DateTimeOffset.UtcNow);
                if (removed > 0) _logger.LogInformation("Session cleanup removed {Count} expired/revoked sessions.", removed);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Session cleanup failed.");
            }

            try { await Task.Delay(_interval, stoppingToken); }
            catch (TaskCanceledException) { break; }
        }
    }
}
