using ChefBot.Contracts.Messages;

namespace ChefBot.Contracts.Services;

/// <summary>
/// The shopping that needs no plan: things put on the shopping list by hand, the household's grocery stores, and
/// sending what is left to buy to to-do apps. Buying from a plan's own list goes through <see cref="IPlanManager"/>.
/// </summary>
public interface IShoppingManager
{
    /// <summary>What was put on the shopping list by hand, each with the store it is bought at.</summary>
    Task<IReadOnlyList<ManualShoppingItemResponse>> ListManualItemsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Puts something on the shopping list by hand, with or without a plan. Adding the same thing in the same unit
    /// again adds to the amount already listed. Returns the whole hand-added list.
    /// </summary>
    Task<IReadOnlyList<ManualShoppingItemResponse>> AddManualItemAsync(NewShoppingItem request, CancellationToken cancellationToken);

    /// <summary>Takes a hand-added item off the shopping list without buying it. Returns the whole hand-added list.</summary>
    Task<IReadOnlyList<ManualShoppingItemResponse>> RemoveManualItemAsync(Guid itemId, CancellationToken cancellationToken);

    /// <summary>
    /// Buys a hand-added item: it leaves the list and goes into the pantry, and open plans' shopping lists drop what it
    /// covers. Works whether or not a plan is confirmed. Returns the whole hand-added list.
    /// </summary>
    Task<IReadOnlyList<ManualShoppingItemResponse>> PurchaseManualItemAsync(Guid itemId, PurchaseDetails details, CancellationToken cancellationToken);

    /// <summary>Buys every hand-added item on the same day. Returns the hand-added list, which is then empty.</summary>
    Task<IReadOnlyList<ManualShoppingItemResponse>> PurchaseAllManualItemsAsync(PurchaseAllRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Buys a hand-added item's ingredient at another store from now on, like <see cref="IPlanManager.SetShoppingStoreAsync"/>.
    /// Returns the whole hand-added list.
    /// </summary>
    Task<IReadOnlyList<ManualShoppingItemResponse>> SetManualItemStoreAsync(
        Guid itemId, ShoppingStoreRequest request, CancellationToken cancellationToken);

    /// <summary>The to-do apps the shopping list can be sent to, in their saved order. Tokens are never included.</summary>
    Task<IReadOnlyList<ShoppingTargetResponse>> GetShoppingTargetsAsync(CancellationToken cancellationToken);

    /// <summary>Replaces the to-do apps the shopping list can be sent to. A target sent without a token keeps its saved one.</summary>
    /// <exception cref="RuleViolationException">A target is missing its address, list or token, or two share a name.</exception>
    Task<IReadOnlyList<ShoppingTargetResponse>> SaveShoppingTargetsAsync(SaveShoppingTargetsRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Adds what is left to buy to a to-do app, one item per thing to buy with its amount, store and meals. Nothing
    /// is ticked off in ChefBot. Sending again adds the items again.
    /// </summary>
    /// <exception cref="NotFoundException">The to-do app or the plan doesn't exist.</exception>
    /// <exception cref="RuleViolationException">Nothing is left to buy.</exception>
    Task<SendShoppingListResult> SendShoppingListAsync(SendShoppingListRequest request, CancellationToken cancellationToken);

    /// <summary>Adds one test item to a to-do app, so its settings can be checked.</summary>
    /// <exception cref="NotFoundException">The to-do app doesn't exist.</exception>
    Task<SendShoppingListResult> SendTestShoppingItemAsync(Guid targetId, CancellationToken cancellationToken);

    /// <summary>The household's stores, the known stores that can be added, and the ingredient names a store can list.</summary>
    Task<GroceryStoresResponse> GetStoresAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Replaces the household's stores and rebuilds the shopping lists of every plan whose week hasn't ended.
    /// With no stores, shopping lists are grouped by food group.
    /// </summary>
    Task<GroceryStoresResponse> SaveStoresAsync(SaveGroceryStoresRequest request, CancellationToken cancellationToken);
}
