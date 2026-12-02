using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.ResourceAccess.Contracts.Services;

/// <summary>The household's grocery stores, and the to-do apps the shopping list can be sent to.</summary>
public interface IShoppingSettingsAccess
{
    /// <summary>The household's stores in their saved order. Empty when none are set up.</summary>
    Task<List<GroceryStore>> ListStoresAsync(CancellationToken cancellationToken);

    /// <summary>Makes the saved stores exactly these, matched by id: others are removed.</summary>
    Task SaveStoresAsync(IReadOnlyList<GroceryStore> stores, CancellationToken cancellationToken);

    /// <summary>The to-do apps the shopping list can be sent to, in their saved order. Empty when none are set up.</summary>
    Task<List<ShoppingTarget>> ListShoppingTargetsAsync(CancellationToken cancellationToken);

    /// <summary>Makes the saved to-do apps exactly these, matched by id: others are removed.</summary>
    Task SaveShoppingTargetsAsync(IReadOnlyList<ShoppingTarget> targets, CancellationToken cancellationToken);
}
