using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Data.UnitOfWork;
using AegisVault.Api.Domain.Entities.App;
using Microsoft.EntityFrameworkCore;

namespace AegisVault.Api.Data.Mappers.App;

public class ReauthenticationChallengesMapper : IReauthenticationChallengesMapper
{
    private readonly AppDbContext _context;

    public ReauthenticationChallengesMapper(AppDbContext context)
    {
        _context = context;
    }

    public async Task<ReauthenticationChallenge?> FindChallengeByIdAsync(Guid challengeId)
    {
        return await _context.ReauthenticationChallenges
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.ReauthChallengeId == challengeId);
    }

    public async Task InsertChallengeAsync(ReauthenticationChallenge challenge)
    {
        await _context.ReauthenticationChallenges.AddAsync(challenge);
        await _context.SaveChangesAsync();
    }

    public async Task UpdateChallengeStatusAsync(Guid challengeId, ChallengeStatus status)
    {
        var challenge = await _context.ReauthenticationChallenges
            .FirstOrDefaultAsync(c => c.ReauthChallengeId == challengeId);

        if (challenge != null)
        {
            challenge.Status = status;
            await _context.SaveChangesAsync();
        }
    }
}