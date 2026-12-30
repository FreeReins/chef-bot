using ChefBot.Contracts.Messages;
using ChefBot.Contracts.Services;
using ChefBot.Planning.Engines;
using ChefBot.Planning.Engines.Contracts;
using ChefBot.Planning.Mapping;
using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;
using ChefBot.Utilities;

namespace ChefBot.Planning.Managers;

/// <inheritdoc cref="IShoppingManager"/>
/// <remarks>
/// Open plans follow its changes in the background: buying publishes <see cref="PantryChanged"/>, and changing the
/// stores <see cref="GroceryStoresChanged"/>. Changes run one at a time with the plans' (<see cref="PlanWriteLock"/>).
/// </remarks>
internal sealed class ShoppingManager(
    IPantryAccess pantry,
    IShoppingListAccess shoppingList,
    IShoppingSettingsAccess shoppingSettings,
    IAdvancedSettingsAccess advancedSettings,
    IFeatureSettingsAccess featureSettings,
    IKnownStoreAccess knownStores,
    IToDoListAccess toDoLists,
    IMessageAccess messages,
    ShoppingEngine shopping,
    PlanValidationEngine planValidation,
    ShoppingValidationEngine shoppingValidation,
    Purchases purchases,
    IngredientCatalog catalog,
    PlanWriteLock writeLock,
    TimeProvider clock) : IShoppingManager
{
    public async Task<IReadOnlyList<ManualShoppingItemResponse>> ListManualItemsAsync(CancellationToken cancellationToken) =>
        DescribeManualItems(await shoppingList.ListAsync(cancellationToken), await shoppingSettings.ListStoresAsync(cancellationToken));

    public async Task<IReadOnlyList<ManualShoppingItemResponse>> AddManualItemAsync(NewShoppingItem request, CancellationToken cancellationToken)
    {
        shoppingValidation.ShoppingRequest(request);
        using var _ = await writeLock.AcquireAsync(cancellationToken);
        var list = await shoppingList.ListAsync(cancellationToken);
        var item = shopping.AddToList(list, catalog.Identify(request.Name), request.Quantity, request.Unit.NormalizeUnit(), clock.Today());

        await shoppingList.SaveAsync(item, cancellationToken);
        await messages.CommitAsync(cancellationToken, new ManualShoppingChanged());
        return await ListManualItemsAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ManualShoppingItemResponse>> RemoveManualItemAsync(Guid itemId, CancellationToken cancellationToken)
    {
        using var _ = await writeLock.AcquireAsync(cancellationToken);
        var item = await shoppingValidation.ManualShoppingItemAsync(itemId, cancellationToken);
        await shoppingList.RemoveAsync(item.Id, cancellationToken);
        await messages.CommitAsync(cancellationToken, new ManualShoppingChanged());
        return await ListManualItemsAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ManualShoppingItemResponse>> PurchaseManualItemAsync(
        Guid itemId, PurchaseDetails details, CancellationToken cancellationToken)
    {
        using var _ = await writeLock.AcquireAsync(cancellationToken);
        var item = await shoppingValidation.ManualShoppingItemAsync(itemId, cancellationToken);
        await purchases.StockAsync(item, details, cancellationToken);
        await messages.CommitAsync(cancellationToken, new ManualShoppingChanged());
        await AnnounceBoughtAsync(cancellationToken);
        return await ListManualItemsAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ManualShoppingItemResponse>> PurchaseAllManualItemsAsync(
        PurchaseAllRequest request, CancellationToken cancellationToken)
    {
        using var _ = await writeLock.AcquireAsync(cancellationToken);
        var bought = await purchases.StockManualItemsAsync(request, cancellationToken);
        if (purchases.Haul(null, bought, request) is { } haul)
        {
            await messages.PublishAsync(haul);
        }

        await messages.CommitAsync(cancellationToken, new ManualShoppingChanged());
        if (bought > 0)
        {
            await AnnounceBoughtAsync(cancellationToken);
        }

        return await ListManualItemsAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ManualShoppingItemResponse>> SetManualItemStoreAsync(
        Guid itemId, ShoppingStoreRequest request, CancellationToken cancellationToken)
    {
        using var _ = await writeLock.AcquireAsync(cancellationToken);
        var item = await shoppingValidation.ManualShoppingItemAsync(itemId, cancellationToken);
        var stores = await shoppingSettings.ListStoresAsync(cancellationToken);
        shopping.SendTo(stores, item, shoppingValidation.StoreNamed(stores, request.Store));

        await shoppingSettings.SaveStoresAsync(stores, cancellationToken);
        await messages.CommitAsync(
            cancellationToken,
            new GroceryStoresChanged(), // the open plans follow in the background
            new ManualShoppingChanged());
        return DescribeManualItems(await shoppingList.ListAsync(cancellationToken), stores);
    }

    public async Task<IReadOnlyList<ShoppingTargetResponse>> GetShoppingTargetsAsync(CancellationToken cancellationToken) =>
        (await shoppingSettings.ListShoppingTargetsAsync(cancellationToken)).Select(target => target.ToResponse()).ToList();

    public async Task<IReadOnlyList<ShoppingTargetResponse>> SaveShoppingTargetsAsync(
        SaveShoppingTargetsRequest request, CancellationToken cancellationToken)
    {
        var current = await shoppingSettings.ListShoppingTargetsAsync(cancellationToken);
        var targets = shoppingValidation.ShoppingTargets(request.Targets, current).ToShoppingTargets(current);

        await shoppingSettings.SaveShoppingTargetsAsync(targets, cancellationToken);
        await messages.CommitAsync(cancellationToken);
        return targets.Select(target => target.ToResponse()).ToList();
    }

    public async Task<SendShoppingListResult> SendShoppingListAsync(SendShoppingListRequest request, CancellationToken cancellationToken)
    {
        (await featureSettings.GetFeaturesAsync(cancellationToken)).RequireToDoApps();
        var target = shoppingValidation.ShoppingTarget(await shoppingSettings.ListShoppingTargetsAsync(cancellationToken), request.TargetId);
        var today = clock.Today();
        var toBuy = new List<OverviewLine>();
        if (request.PlanId is Guid planId)
        {
            var plan = await planValidation.PlanAsync(planId, cancellationToken);
            var overview = shopping.BuildOverview(plan, await pantry.ListAsync(cancellationToken), today, (await advancedSettings.GetAdvancedAsync(cancellationToken)).ExpiringSoonDays);
            toBuy.AddRange(overview.Ingredients.Where(line => line.Status == IngredientStatus.ToBuy));
        }

        var stores = await shoppingSettings.ListStoresAsync(cancellationToken);
        toBuy.AddRange((await shoppingList.ListAsync(cancellationToken)).Select(item => new OverviewLine(
            item.DisplayName, IngredientStatus.ToBuy, item.Quantity, item.Unit, shopping.StoreFor(item, today.Month, stores),
            catalog.Get(item.CatalogName)?.Group ?? IngredientGroup.Other, null, false, [], null,
            catalog.Get(item.CatalogName)?.Area ?? StoreArea.Other, item.ExtraAmounts, item.OrInstead())));

        var items = shopping.ToDoItems(toBuy);
        Rule.Require(items.Count != 0, "Nothing is left to buy, so nothing was sent.");

        var delivery = await toDoLists.SendAsync(target, items, cancellationToken);
        return new SendShoppingListResult(delivery.Sent, items.Count, delivery.Problem);
    }

    public async Task<SendShoppingListResult> SendTestShoppingItemAsync(Guid targetId, CancellationToken cancellationToken)
    {
        (await featureSettings.GetFeaturesAsync(cancellationToken)).RequireToDoApps();
        var target = shoppingValidation.ShoppingTarget(await shoppingSettings.ListShoppingTargetsAsync(cancellationToken), targetId);
        var delivery = await toDoLists.SendAsync(
            target, [new ToDoItem("Test item from ChefBot", "Sent to check the connection. You can delete it.")], cancellationToken);
        return new SendShoppingListResult(delivery.Sent, 1, delivery.Problem);
    }

    public async Task<GroceryStoresResponse> GetStoresAsync(CancellationToken cancellationToken) =>
        DescribeStores(await shoppingSettings.ListStoresAsync(cancellationToken));

    public async Task<GroceryStoresResponse> SaveStoresAsync(SaveGroceryStoresRequest request, CancellationToken cancellationToken)
    {
        var details = shoppingValidation.GroceryStores(request.Stores);
        using var _ = await writeLock.AcquireAsync(cancellationToken);
        var stores = details.ToStores(await shoppingSettings.ListStoresAsync(cancellationToken));

        await shoppingSettings.SaveStoresAsync(stores, cancellationToken);
        await messages.CommitAsync(cancellationToken, new GroceryStoresChanged()); // the open plans follow in the background
        return DescribeStores(stores);
    }

    /// <summary>
    /// After hand-added items were bought and committed, lets the open plans follow the pantry they went into, in the
    /// background. A second commit, because the pantry is read from the database: what was bought counts once it is saved.
    /// </summary>
    private Task AnnounceBoughtAsync(CancellationToken cancellationToken) =>
        messages.CommitAsync(cancellationToken, new PantryChanged());

    private IReadOnlyList<ManualShoppingItemResponse> DescribeManualItems(IReadOnlyList<ManualShoppingItem> list, IReadOnlyList<GroceryStore> stores)
    {
        var month = clock.Today().Month;
        return list
            .Select(item => item.ToResponse(shopping.StoreFor(item, month, stores), catalog))
            .OrderBy(item => item.Store, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private GroceryStoresResponse DescribeStores(IReadOnlyList<GroceryStore> stores) => new(
        stores.Select(store => store.ToResponse()).ToList(),
        knownStores.All().Select(store => store.ToResponse()).ToList(),
        shopping.BuyableIngredients());
}
