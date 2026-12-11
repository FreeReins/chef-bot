using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;
using ChefBot.ResourceAccess.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ChefBot.ResourceAccess;

/// <inheritdoc cref="IAchievementAccess"/>
internal sealed class AchievementAccess(ChefBotDbContext db) : IAchievementAccess
{
    public async Task<List<AchievementUnlock>> ListAsync(CancellationToken cancellationToken) =>
        await db.AchievementUnlocks.AsNoTracking()
            .OrderBy(unlock => unlock.EarnedAt)
            .ThenBy(unlock => unlock.Id)
            .ProjectToContract()
            .ToListAsync(cancellationToken);

    public Task AddAsync(AchievementUnlock unlock, CancellationToken cancellationToken)
    {
        db.AchievementUnlocks.Add(unlock.ToEntity());
        return Task.CompletedTask;
    }
}
