using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Data.UnitOfWork;
using AegisVault.Api.Domain.Entities.App;
using Microsoft.EntityFrameworkCore;

namespace AegisVault.Api.Data.Mappers.App;

public class TrustedRecipientMapper : ITrustedRecipientMapper
{
    private readonly AppDbContext db;

    public TrustedRecipientMapper(AppDbContext db)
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

    public Task AddAsync(TrustedRecipient recipient, CancellationToken cancellationToken)
    {
        db.TrustedRecipients.Add(recipient);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<TrustedRecipient>> GetByUserIdAsync(Guid userId, bool includeRemoved, CancellationToken cancellationToken)
    {
        // Filter the enum status in memory: EF mistranslates enum comparisons in a
        // SQL WHERE clause into a malformed type cast ("users.recipient_status").
        var recipients = await db.TrustedRecipients.AsNoTracking()
            .Where(recipient => recipient.UserId == userId)
            .OrderByDescending(recipient => recipient.CreatedAt)
            .ToListAsync(cancellationToken);

        return includeRemoved
            ? recipients
            : recipients.Where(recipient => recipient.Status != RecipientStatus.REMOVED).ToList();
    }

    public Task<TrustedRecipient?> GetByIdAsync(Guid trustedRecipientId, CancellationToken cancellationToken)
    {
        return db.TrustedRecipients.FirstOrDefaultAsync(recipient => recipient.TrustedRecipientId == trustedRecipientId, cancellationToken);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        return db.SaveChangesAsync(cancellationToken);
    }
}