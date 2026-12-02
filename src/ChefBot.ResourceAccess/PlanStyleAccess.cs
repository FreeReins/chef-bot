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
            .Select(style => style.ToContract())
            .ToList();

    public async Task SavePlanStylesAsync(IReadOnlyList<PlanStyle> styles, CancellationToken cancellationToken)
    {
        var tracked = await db.PlanStyles.ToDictionaryAsync(style => style.Id, cancellationToken);
        var wanted = styles.Select(style => style.ToEntity()).ToList();
        var wantedIds = wanted.Select(style => style.Id).ToHashSet();

        db.PlanStyles.RemoveRange(tracked.Values.Where(style => !wantedIds.Contains(style.Id)));
        foreach (var fresh in wanted)
        {
            if (tracked.TryGetValue(fresh.Id, out var row))
            {
                db.CopyInto(row, fresh);
            }
            else
            {
                db.PlanStyles.Add(fresh);
            }
        }
    }
}
