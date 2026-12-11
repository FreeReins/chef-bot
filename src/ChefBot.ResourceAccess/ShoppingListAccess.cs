using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;
using ChefBot.ResourceAccess.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ChefBot.ResourceAccess;

/// <inheritdoc cref="IShoppingListAccess"/>
internal sealed class ShoppingListAccess(ChefBotDbContext db) : IShoppingListAccess
{
    public async Task<List<ManualShoppingItem>> ListAsync(CancellationToken cancellationToken) =>
        (await db.ManualShoppingItems.ToListAsync(cancellationToken)).ToContractList();

    public async Task<ManualShoppingItem?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        (await db.ManualShoppingItems.FindAsync([id], cancellationToken))?.ToContract();

    public async Task SaveAsync(ManualShoppingItem item, CancellationToken cancellationToken)
    {
        var tracked = await db.ManualShoppingItems.FindAsync([item.Id], cancellationToken);
        if (tracked is not null)
        {
            item.ToEntity(tracked);
        }
        else
        {
            db.ManualShoppingItems.Add(item.ToEntity());
        }
    }

    public async Task RemoveAsync(Guid id, CancellationToken cancellationToken)
    {
        var item = await db.ManualShoppingItems.FindAsync([id], cancellationToken);
        if (item is not null)
        {
            db.ManualShoppingItems.Remove(item);
        }
    }
}
