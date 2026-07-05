using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Data.UnitOfWork;
using AegisVault.Api.Domain.Entities.App;
using Microsoft.EntityFrameworkCore;

namespace AegisVault.Api.Data.Mappers.App;

public class WalletProfileMapper : IWalletProfileMapper
{
    private readonly AppDbContext db;

    public WalletProfileMapper(AppDbContext db)
    {
        this.db = db;
    }

    public Task<bool> UserExistsAsync(Guid userId, CancellationToken cancellationToken)
    {
        return db.UserAccounts.AnyAsync(user => user.UserId == userId, cancellationToken);
    }

    public async Task EnsureUserAccountAsync(Guid userId, string email, string displayName, UserRole role, CancellationToken cancellationToken)
    {
        if (await UserExistsAsync(userId, cancellationToken))
        {
            return;
        }

        var now = DateTimeOffset.UtcNow;
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO users.user_account
                (user_id, email, display_name, role, account_status, created_at, updated_at)
            VALUES
                ({userId}, {email}, {displayName}, {role.ToString()}::users.user_role, {AccountStatus.ACTIVE.ToString()}::users.account_status, {now}, {now})
            ON CONFLICT (user_id) DO NOTHING
            """, cancellationToken);
    }

    public Task AddAsync(WalletProfile wallet, CancellationToken cancellationToken)
    {
        db.WalletProfiles.Add(wallet);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<WalletProfile>> GetByUserIdAsync(Guid userId, bool includeInactive, CancellationToken cancellationToken)
    {
        var query = db.WalletProfiles.AsNoTracking().Where(wallet => wallet.UserId == userId);
        if (!includeInactive)
        {
            query = query.Where(wallet => wallet.IsActive);
        }

        return await query
            .OrderByDescending(wallet => wallet.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public Task<WalletProfile?> GetByIdAsync(Guid walletProfileId, CancellationToken cancellationToken)
    {
        return db.WalletProfiles.FirstOrDefaultAsync(wallet => wallet.WalletProfileId == walletProfileId, cancellationToken);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        return db.SaveChangesAsync(cancellationToken);
    }
}