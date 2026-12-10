using ChefBot.Contracts.Messages;
using ChefBot.Planning.Engines;
using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;
using ChefBot.Utilities;

namespace ChefBot.Planning.Managers;

/// <summary>
/// Puts what was bought into the pantry: items on a plan's list for <see cref="PlanManager"/>, and things added to the
/// list by hand for both it and <see cref="ShoppingManager"/>. Only saves; the manager holds the
/// <see cref="PlanWriteLock"/>, publishes and commits.
/// </summary>
internal sealed class Purchases(
    IPantryAccess pantry,
    IShoppingListAccess shoppingList,
    IShoppingSettingsAccess shoppingSettings,
    ShoppingEngine shopping,
    IngredientEngine ingredientEngine,
    TimeProvider clock)
{
    /// <summary>Whether something bought at <paramref name="store"/> is wanted: everything when no store is asked for.</summary>
    public static bool AtStore(string store, string? wanted) =>
        wanted is null || string.Equals(store, wanted.Trim(), StringComparison.OrdinalIgnoreCase);

    /// <summary>Ticks a plan's shopping item off and puts it in the pantry.</summary>
    public async Task StockAsync(ShoppingItem item, PurchaseDetails details, CancellationToken cancellationToken)
    {
        item.PurchasedOn = await AddAmountsToPantryAsync(item, item.Quantity, item.Unit, item.ExtraAmounts, details, cancellationToken);
        item.IsPurchased = true;
    }

    /// <summary>Takes a hand-added item off the list and puts it in the pantry.</summary>
    public async Task StockAsync(ManualShoppingItem item, PurchaseDetails details, CancellationToken cancellationToken)
    {
        await AddAmountsToPantryAsync(item, item.Quantity, item.Unit, item.ExtraAmounts, details, cancellationToken);
        await shoppingList.RemoveAsync(item.Id, cancellationToken);
    }

    /// <summary>
    /// Buys everything added by hand on the same day, or only what is bought at the store asked for (worked out as the
    /// list shows it). Returns how many things were bought.
    /// </summary>
    public async Task<int> StockManualItemsAsync(PurchaseAllRequest request, CancellationToken cancellationToken)
    {
        IReadOnlyList<ManualShoppingItem> list = await shoppingList.ListAsync(cancellationToken);
        if (request.Store is not null)
        {
            var stores = await shoppingSettings.ListStoresAsync(cancellationToken);
            var month = clock.Today().Month;
            list = list.Where(item => AtStore(shopping.StoreFor(item, month, stores), request.Store)).ToList();
        }

        foreach (var item in list)
        {
            await StockAsync(item, new PurchaseDetails(request.PurchasedOn), cancellationToken);
        }

        return list.Count;
    }

    /// <summary>
    /// The shopping trip that bought everything left on the list, for the food history; null when it bought nothing.
    /// A shop recorded on a later day keeps its day but no time.
    /// </summary>
    public ShoppingDone? Haul(Guid? planId, int bought, PurchaseAllRequest request)
    {
        if (bought == 0)
        {
            return null;
        }

        var today = clock.Today();
        return new ShoppingDone(
            planId, bought, request.PurchasedOn ?? today, request.PurchasedOn is { } on && on != today ? null : clock.GetUtcNow());
    }

    /// <summary>
    /// Saves something bought to the pantry: its main amount and, unless the person said how much they bought, each
    /// amount that couldn't be added to it. Returns the day it was bought.
    /// </summary>
    private async Task<DateOnly> AddAmountsToPantryAsync(
        IIngredientRef ingredient, decimal? listed, string unit, IReadOnlyList<ShoppingAmount> extra, PurchaseDetails details,
        CancellationToken cancellationToken)
    {
        var purchasedOn = await AddToPantryAsync(ingredient, listed, unit, details, cancellationToken);
        if (details.Quantity is null)
        {
            foreach (var amount in extra)
            {
                await AddToPantryAsync(ingredient, amount.Quantity, amount.Unit, details, cancellationToken);
            }
        }

        return purchasedOn;
    }

    /// <summary>Saves something bought to the pantry. Returns the day it was bought.</summary>
    private async Task<DateOnly> AddToPantryAsync(
        IIngredientRef ingredient, decimal? listed, string unit, PurchaseDetails details, CancellationToken cancellationToken)
    {
        var purchasedOn = details.PurchasedOn ?? clock.Today();
        var quantity = details.Quantity ?? listed;
        ShoppingValidationEngine.Stock(quantity, purchasedOn, details.ExpiresOn);

        await pantry.SaveAsync(ingredientEngine.ToPantryItem(ingredient, quantity, unit, purchasedOn, details.ExpiresOn), cancellationToken);
        return purchasedOn;
    }
}
