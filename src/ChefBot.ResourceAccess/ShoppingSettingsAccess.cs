using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;
using ChefBot.ResourceAccess.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ChefBot.ResourceAccess;

/// <inheritdoc cref="IShoppingSettingsAccess"/>
internal sealed class ShoppingSettingsAccess(ChefBotDbContext db) : IShoppingSettingsAccess
{
    public async Task<List<GroceryStore>> ListStoresAsync(CancellationToken cancellationToken) =>
        (await db.GroceryStores.ToListAsync(cancellationToken))
            .OrderBy(store => store.Position)
            .Select(store => store.ToContract())
            .ToList();

    public async Task SaveStoresAsync(IReadOnlyList<GroceryStore> stores, CancellationToken cancellationToken)
    {
        var tracked = await db.GroceryStores.ToDictionaryAsync(store => store.Id, cancellationToken);
        var wanted = stores.Select(store => store.ToEntity()).ToList();
        var wantedIds = wanted.Select(store => store.Id).ToHashSet();

        db.GroceryStores.RemoveRange(tracked.Values.Where(store => !wantedIds.Contains(store.Id)));
        foreach (var fresh in wanted)
        {
            if (tracked.TryGetValue(fresh.Id, out var row))
            {
                db.CopyInto(row, fresh);
            }
            else
            {
                db.GroceryStores.Add(fresh);
            }
        }
    }

    public async Task<List<ShoppingTarget>> ListShoppingTargetsAsync(CancellationToken cancellationToken) =>
        (await db.ShoppingTargets.ToListAsync(cancellationToken))
            .OrderBy(target => target.Position)
            .Select(target => target.ToContract())
            .ToList();

    public async Task SaveShoppingTargetsAsync(IReadOnlyList<ShoppingTarget> targets, CancellationToken cancellationToken)
    {
        var tracked = await db.ShoppingTargets.ToDictionaryAsync(target => target.Id, cancellationToken);
        var wanted = targets.Select(target => target.ToEntity()).ToList();
        var wantedIds = wanted.Select(target => target.Id).ToHashSet();

        db.ShoppingTargets.RemoveRange(tracked.Values.Where(target => !wantedIds.Contains(target.Id)));
        foreach (var fresh in wanted)
        {
            if (tracked.TryGetValue(fresh.Id, out var row))
            {
                db.CopyInto(row, fresh);
            }
            else
            {
                db.ShoppingTargets.Add(fresh);
            }
        }
    }
}
