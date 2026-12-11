using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;
using ChefBot.ResourceAccess.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ChefBot.ResourceAccess;

/// <inheritdoc cref="IPlanStyleAccess"/>
internal sealed class PlanStyleAccess(ChefBotDbContext db) : IPlanStyleAccess
{
    public async Task<List<PlanStyle>> ListPlanStylesAsync(CancellationToken cancellationToken) =>
        (await db.PlanStyles.ToListAsync(cancellationToken))
            .OrderBy(style => style.Position)
            .ToContractList();

    public async Task SavePlanStylesAsync(IReadOnlyList<PlanStyle> styles, CancellationToken cancellationToken)
    {
        var tracked = await db.PlanStyles.ToDictionaryAsync(style => style.Id, cancellationToken);
        var wantedIds = styles.Select(style => style.Id).ToHashSet();

        db.PlanStyles.RemoveRange(tracked.Values.Where(style => !wantedIds.Contains(style.Id)));
        foreach (var style in styles)
        {
            if (tracked.TryGetValue(style.Id, out var row))
            {
                style.ToEntity(row);
            }
            else
            {
                db.PlanStyles.Add(style.ToEntity());
            }
        }
    }
}
