using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Data.UnitOfWork;
using AegisVault.Api.Domain.Entities.App;
using Microsoft.EntityFrameworkCore;

namespace AegisVault.Api.Data.Mappers.App;

public class UserRiskThresholdMapper : iUserRiskThresholdReadMapper, iUserRiskThresholdWriteMapper
{
    private readonly AppDbContext db;

    public UserRiskThresholdMapper(AppDbContext db)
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

    public async Task<IReadOnlyList<UserRiskThreshold>> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken)
    {
        return await db.UserRiskThresholds
            .Where(threshold => threshold.UserId == userId)
            .ToListAsync(cancellationToken);
    }

    public async Task UpsertAsync(Guid userId, Guid parameterId, string thresholdValue, DateTimeOffset updatedAt, CancellationToken cancellationToken)
    {
        var threshold = await db.UserRiskThresholds
            .FirstOrDefaultAsync(item => item.UserId == userId && item.ParameterId == parameterId, cancellationToken);

        if (threshold is null)
        {
            threshold = new UserRiskThreshold
            {
                ThresholdId = Guid.NewGuid(),
                UserId = userId,
                ParameterId = parameterId,
                CreatedAt = updatedAt,
            };
            db.UserRiskThresholds.Add(threshold);
        }

        threshold.ThresholdValue = thresholdValue;
        threshold.UpdatedAt = updatedAt;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        return db.SaveChangesAsync(cancellationToken);
    }
}
