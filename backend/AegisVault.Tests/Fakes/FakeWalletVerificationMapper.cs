using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Tests.Fakes;

// In-memory iWalletVerificationMapper. GetLatestPendingAsync mirrors the real "latest PENDING" query.
public class FakeWalletVerificationMapper : iWalletVerificationMapper
{
    public List<WalletVerificationChallenge> Store { get; } = new();

    public Task AddAsync(WalletVerificationChallenge challenge, CancellationToken cancellationToken)
    {
        Store.Add(challenge);
        return Task.CompletedTask;
    }

    public Task<WalletVerificationChallenge?> GetLatestPendingAsync(Guid walletProfileId, CancellationToken cancellationToken)
        => Task.FromResult(Store
            .Where(c => c.WalletProfileId == walletProfileId && c.Status == ChallengeStatus.PENDING)
            .OrderByDescending(c => c.IssuedAt)
            .FirstOrDefault());

    public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
