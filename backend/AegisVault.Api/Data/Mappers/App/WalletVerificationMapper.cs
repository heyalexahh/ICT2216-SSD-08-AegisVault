using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Data.UnitOfWork;
using AegisVault.Api.Domain.Entities.App;
using Microsoft.EntityFrameworkCore;

namespace AegisVault.Api.Data.Mappers.App;

public class WalletVerificationMapper : IWalletVerificationMapper
{
    private readonly AppDbContext db;

    public WalletVerificationMapper(AppDbContext db)
    {
        this.db = db;
    }

    public Task AddAsync(WalletVerificationChallenge challenge, CancellationToken cancellationToken)
    {
        db.WalletVerificationChallenges.Add(challenge);
        return Task.CompletedTask;
    }

    public async Task<WalletVerificationChallenge?> GetLatestPendingAsync(Guid walletProfileId, CancellationToken cancellationToken)
    {
        // Filter the enum status in memory: EF mistranslates enum comparisons in a
        // SQL WHERE clause into a malformed type cast ("users.challenge_status").
        var challenges = await db.WalletVerificationChallenges
            .Where(challenge => challenge.WalletProfileId == walletProfileId)
            .OrderByDescending(challenge => challenge.IssuedAt)
            .ToListAsync(cancellationToken);

        return challenges.FirstOrDefault(challenge => challenge.Status == ChallengeStatus.PENDING);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        return db.SaveChangesAsync(cancellationToken);
    }
}