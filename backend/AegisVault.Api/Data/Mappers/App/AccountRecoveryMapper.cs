using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Data.UnitOfWork;
using AegisVault.Api.Domain.Entities.App;
using Microsoft.EntityFrameworkCore;

namespace AegisVault.Api.Data.Mappers.App;

public class AccountRecoveryMapper : IAccountRecoveryMapper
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
        // Pass the enum as a variable so EF Core parameterises it (Npgsql then uses the mapped
        // enum type). Inlining `RecoveryCodeType.BACKUP_CODE` as a constant makes EF emit
        // `'BACKUP_CODE'::"users.recovery_code_type"` — a broken cast that Postgres treats as
        // "type literally named users.recovery_code_type" instead of "type recovery_code_type
        // in schema users".
        var backupType = RecoveryCodeType.BACKUP_CODE;
        return await _context.RecoveryCodes
            .AsNoTracking()
            .Where(c => c.UserId == userId
                && c.CodeType == backupType
                && c.ConsumedAt == null)
            .ToListAsync();
    }

    // Wipe the user's existing un-consumed backup codes — used when regenerating a full set so
    // the old set doesn't pollute lookups. Consumed rows are kept as an audit trail.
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