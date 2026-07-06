using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Data.UnitOfWork;
using AegisVault.Api.Domain.Entities.App;
using Microsoft.EntityFrameworkCore;

namespace AegisVault.Api.Data.Mappers.App;

public class UserCredentialMapper : iUserCredentialMapper
{
    private readonly AppDbContext _context;

    public UserCredentialMapper(AppDbContext context)
    {
        _context = context;
    }

    public async Task<UserCredentials?> FindCredentialByUserIdAsync(Guid userId)
    {
        return await _context.UserCredentials
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.UserId == userId);
    }

    public async Task UpdatePasswordHashAsync(Guid userId, string passwordHash)
    {
        var credential = await _context.UserCredentials
            .FirstOrDefaultAsync(c => c.UserId == userId);
        
        if (credential != null)
        {
            credential.PasswordHash = passwordHash;
            credential.PasswordChangedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
        }
    }

    public async Task UpdateTotpSecretAsync(Guid userId, string totpSecretEncrypted)
    {
        var credential = await _context.UserCredentials
            .FirstOrDefaultAsync(c => c.UserId == userId);

        if (credential != null)
        {
            credential.TotpSecretEncrypted = totpSecretEncrypted;
            credential.TotpRotatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
        }
    }

    public async Task SetTotpEnabledAsync(Guid userId, bool enabled)
    {
        var credential = await _context.UserCredentials
            .FirstOrDefaultAsync(c => c.UserId == userId);

        if (credential != null)
        {
            credential.TotpEnabled = enabled;
            await _context.SaveChangesAsync();
        }
    }

    public async Task UpdateFailedLoginCountAsync(Guid userId, int count)
    {
        var credential = await _context.UserCredentials
            .FirstOrDefaultAsync(c => c.UserId == userId);

        if (credential != null)
        {
            credential.FailedLoginCount = count;
            await _context.SaveChangesAsync();
        }
    }

    public async Task UpdateLockedUntilAsync(Guid userId, DateTimeOffset? lockedUntil)
    {
        var credential = await _context.UserCredentials
            .FirstOrDefaultAsync(c => c.UserId == userId);

        if (credential != null)
        {
            credential.LockedUntil = lockedUntil;
            await _context.SaveChangesAsync();
        }
    }

    public async Task UpdateTotpLastStepAsync(Guid userId, long step)
    {
        var credential = await _context.UserCredentials
            .FirstOrDefaultAsync(c => c.UserId == userId);

        if (credential != null)
        {
            credential.TotpLastStep = step;
            await _context.SaveChangesAsync();
        }
    }

}