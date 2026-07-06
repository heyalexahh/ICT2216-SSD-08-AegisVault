using AegisVault.Api.Data.Interfaces.Audit;
using AegisVault.Api.Domain.Entities.Audit;

namespace AegisVault.Api.Domain.Services;

// FSR-6.5 / NFSR-6.1: periodically anchor the audit chain to an internal proof-of-work chain.
// Every interval it takes the audit rows appended since the last anchor, builds a root hash over
// them, and mines a nonce whose anchor hash has at least the configured leading-zero bits.
// The canonical anchor-hash layout matches AuditVerificationControl so verification accepts it.
public sealed class AuditAnchoringService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<AuditAnchoringService> _logger;
    private readonly TimeSpan _interval;
    private readonly int _difficultyBits;

    public AuditAnchoringService(IServiceScopeFactory scopeFactory, IConfiguration configuration, ILogger<AuditAnchoringService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        var minutes = int.TryParse(configuration["Audit:AnchorIntervalMinutes"], out var m) && m > 0 ? m : 60;
        _interval = TimeSpan.FromMinutes(minutes);
        _difficultyBits = int.TryParse(configuration["Audit:AnchorDifficultyBits"], out var d) && d > 0 ? d : 20;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await AnchorOnceAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Audit anchoring run failed.");
            }

            try { await Task.Delay(_interval, stoppingToken); }
            catch (TaskCanceledException) { break; }
        }
    }

    private async Task AnchorOnceAsync(CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var logMapper = scope.ServiceProvider.GetRequiredService<iAuditLogMapper>();
        var anchorMapper = scope.ServiceProvider.GetRequiredService<iAuditAnchorMapper>();
        var hashing = scope.ServiceProvider.GetRequiredService<iAuditHashingService>();

        var tip = await logMapper.GetTipAsync(cancellationToken);
        if (tip is null) return;

        var latestAnchor = await anchorMapper.GetLatestAsync(cancellationToken);
        var first = (latestAnchor?.LastSequenceNo ?? 0) + 1;
        var last = tip.SequenceNo;
        if (last < first) return; // nothing new to anchor

        var covered = await logMapper.GetRangeAsync(first, last, cancellationToken);
        if (covered.Count == 0) return;

        var height = (latestAnchor?.AnchorHeight ?? 0) + 1;
        var anchorTime = DateTimeOffset.UtcNow;
        var tipHash = covered[^1].EntryHash;
        var rootHash = hashing.Sha256Hex(string.Join('|', covered.Select(log => log.EntryHash)));
        var prevAnchorHash = latestAnchor?.AnchorHash;

        var (nonce, anchorHash) = Mine(hashing, height, anchorTime, first, last, tipHash, rootHash, prevAnchorHash, cancellationToken);

        var anchor = new AuditAnchor
        {
            AnchorId = Guid.NewGuid(),
            AnchorHeight = height,
            AnchorTime = anchorTime,
            FirstSequenceNo = first,
            LastSequenceNo = last,
            AuditTipHash = tipHash,
            AnchorRootHash = rootHash,
            AnchorHash = anchorHash,
            PrevAnchorHash = prevAnchorHash,
            PowNonce = nonce,
            DifficultyBits = _difficultyBits,
            StartAuditLogId = covered[0].AuditLogId,
            EndAuditLogId = covered[^1].AuditLogId,
        };

        await anchorMapper.InsertAsync(anchor, cancellationToken);
        await logMapper.AssignAnchorAsync(first, last, anchor.AnchorId, cancellationToken);
        _logger.LogInformation("Anchored audit sequences {First}-{Last} at height {Height} (nonce {Nonce}).", first, last, height, nonce);
    }

    private (long Nonce, string Hash) Mine(
        iAuditHashingService hashing,
        long height,
        DateTimeOffset anchorTime,
        long first,
        long last,
        string tipHash,
        string rootHash,
        string? prevAnchorHash,
        CancellationToken cancellationToken)
    {
        var timeText = anchorTime.ToUniversalTime().ToString("O");
        for (long nonce = 0; ; nonce++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var hash = hashing.Sha256Hex(string.Join('|', new[]
            {
                "audit-anchor-v1",
                height.ToString(),
                timeText,
                first.ToString(),
                last.ToString(),
                tipHash,
                rootHash,
                prevAnchorHash ?? "",
                nonce.ToString(),
                _difficultyBits.ToString(),
            }));
            if (MeetsDifficulty(hash, _difficultyBits)) return (nonce, hash);
        }
    }

    private static bool MeetsDifficulty(string hash, int difficultyBits)
    {
        var fullZeroNibbles = difficultyBits / 4;
        var remainingBits = difficultyBits % 4;
        if (hash.Length < fullZeroNibbles) return false;
        for (var i = 0; i < fullZeroNibbles; i++)
        {
            if (hash[i] != '0') return false;
        }
        if (remainingBits == 0) return true;
        if (hash.Length <= fullZeroNibbles) return false;
        var nibble = Convert.ToInt32(hash[fullZeroNibbles].ToString(), 16);
        var mask = 0xF << (4 - remainingBits);
        return (nibble & mask) == 0;
    }
}
