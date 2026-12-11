using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;
using ChefBot.ResourceAccess.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ChefBot.ResourceAccess;

/// <inheritdoc cref="IPantryAccess"/>
internal sealed class PantryAccess(ChefBotDbContext db) : IPantryAccess
{
    public async Task<List<PantryItem>> ListAsync(CancellationToken cancellationToken) =>
        (await db.PantryItems.ToListAsync(cancellationToken)).Select(item => item.ToContract()).ToList();

    public async Task<PantryItem?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        (await db.PantryItems.FindAsync([id], cancellationToken))?.ToContract();

    public async Task SaveAsync(PantryItem item, CancellationToken cancellationToken)
    {
        var fresh = item.ToEntity();
        var tracked = await db.PantryItems.FindAsync([item.Id], cancellationToken);
        if (tracked is not null)
        {
            db.CopyInto(tracked, fresh);
        }
        else
        {
            db.PantryItems.Add(fresh);
        }
    }

    public async Task RemoveAsync(Guid id, CancellationToken cancellationToken)
    {
        var item = await db.PantryItems.FindAsync([id], cancellationToken);
        if (item is not null)
        {
            db.PantryItems.Remove(item);
        }
    }
}
