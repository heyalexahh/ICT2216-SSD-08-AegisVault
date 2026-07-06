using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Data.UnitOfWork;
using AegisVault.Api.Domain.Entities.App;
using Microsoft.EntityFrameworkCore;

namespace AegisVault.Api.Data.Mappers.App;

public class AccountRecoveryMapper : iAccountRecoveryMapper
{
    private readonly AppDbContext _context;

    public AccountRecoveryMapper(AppDbContext context)
    {
        _context = context;
    }

    public async Task<RecoveryCode?> FindRecoveryCodeAsync(string codeHash)
    {
        return await _context.RecoveryCodes
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.CodeHash == codeHash);
    }

    public async Task InsertRecoveryCodeAsync(RecoveryCode code)
    {
        await _context.RecoveryCodes.AddAsync(code);
        await _context.SaveChangesAsync();
    }

    public async Task InsertRecoveryCodesAsync(IEnumerable<RecoveryCode> codes)
    {
        await _context.RecoveryCodes.AddRangeAsync(codes);
        await _context.SaveChangesAsync();
    }

    public async Task InsertRecoveryCodesAsync(IEnumerable<RecoveryCode> codes)
    {
        await _context.RecoveryCodes.AddRangeAsync(codes);
        await _context.SaveChangesAsync();
    }

    public async Task UpdateRecoveryCodeStatusAsync(Guid recoveryCodeId, bool isConsumed)
    {
        var code = await _context.RecoveryCodes.FindAsync(recoveryCodeId);
        if (code != null)
        {
            code.ConsumedAt = isConsumed ? DateTime.UtcNow : (DateTime?)null;
            await _context.SaveChangesAsync();
        }
    }

    public async Task<List<RecoveryCode>> FindActiveBackupCodesAsync(Guid userId)
    {
        // enum goes through a variable so EF parameterises it. inlining the constant
        // makes EF emit a broken '::"users.recovery_code_type"' cast
        var backupType = RecoveryCodeType.BACKUP_CODE;
        return await _context.RecoveryCodes
            .AsNoTracking()
            .Where(c => c.UserId == userId
                && c.CodeType == backupType
                && c.ConsumedAt == null)
            .ToListAsync();
    }

    public async Task<List<RecoveryCode>> FindActiveEmailOtpCodesAsync(Guid userId)
    {
        var otpType = RecoveryCodeType.EMAIL_OTP;
        var now = DateTimeOffset.UtcNow;
        return await _context.RecoveryCodes
            .AsNoTracking()
            .Where(c => c.UserId == userId
                && c.CodeType == otpType
                && c.ConsumedAt == null
                && c.ExpiresAt > now)
            .ToListAsync();
    }

    // conditional update: only the first caller flips consumed_at, so a code can't be used twice
    public async Task<bool> TryConsumeRecoveryCodeAsync(Guid recoveryCodeId)
    {
        var affected = await _context.RecoveryCodes
            .Where(c => c.RecoveryCodeId == recoveryCodeId && c.ConsumedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.ConsumedAt, DateTimeOffset.UtcNow));
        return affected > 0;
    }

    // only deletes unused codes, consumed rows stay as an audit trail
    public async Task DeleteActiveBackupCodesAsync(Guid userId)
    {
        var backupType = RecoveryCodeType.BACKUP_CODE;
        var rows = await _context.RecoveryCodes
            .Where(c => c.UserId == userId
                && c.CodeType == backupType
                && c.ConsumedAt == null)
            .ToListAsync();
        if (rows.Count > 0)
        {
            _context.RecoveryCodes.RemoveRange(rows);
            await _context.SaveChangesAsync();
        }
    }
}