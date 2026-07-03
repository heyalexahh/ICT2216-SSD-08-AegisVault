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

    public Task<WalletVerificationChallenge?> GetLatestPendingAsync(Guid walletProfileId, CancellationToken cancellationToken)
    {
        return db.WalletVerificationChallenges
            .Where(challenge => challenge.WalletProfileId == walletProfileId && challenge.Status == ChallengeStatus.PENDING)
            .OrderByDescending(challenge => challenge.IssuedAt)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        return db.SaveChangesAsync(cancellationToken);
    }
}