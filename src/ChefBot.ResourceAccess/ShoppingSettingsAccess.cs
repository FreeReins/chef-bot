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
            .ToContractList();

    public async Task SaveStoresAsync(IReadOnlyList<GroceryStore> stores, CancellationToken cancellationToken)
    {
        var tracked = await db.GroceryStores.ToDictionaryAsync(store => store.Id, cancellationToken);
        var wantedIds = stores.Select(store => store.Id).ToHashSet();

        db.GroceryStores.RemoveRange(tracked.Values.Where(store => !wantedIds.Contains(store.Id)));
        foreach (var store in stores)
        {
            if (tracked.TryGetValue(store.Id, out var row))
            {
                store.ToEntity(row);
            }
            else
            {
                db.GroceryStores.Add(store.ToEntity());
            }
        }
    }

    public async Task<List<ShoppingTarget>> ListShoppingTargetsAsync(CancellationToken cancellationToken) =>
        (await db.ShoppingTargets.ToListAsync(cancellationToken))
            .OrderBy(target => target.Position)
            .ToContractList();

    public async Task SaveShoppingTargetsAsync(IReadOnlyList<ShoppingTarget> targets, CancellationToken cancellationToken)
    {
        var tracked = await db.ShoppingTargets.ToDictionaryAsync(target => target.Id, cancellationToken);
        var wantedIds = targets.Select(target => target.Id).ToHashSet();

        db.ShoppingTargets.RemoveRange(tracked.Values.Where(target => !wantedIds.Contains(target.Id)));
        foreach (var target in targets)
        {
            if (tracked.TryGetValue(target.Id, out var row))
            {
                target.ToEntity(row);
            }
            else
            {
                db.ShoppingTargets.Add(target.ToEntity());
            }
        }
    }
}
