namespace ChefBot.ResourceAccess.Contracts.Messages;

public static class GroceryStoreExtensions
{
    /// <summary>True when the store's <see cref="GroceryStore.Items"/> lists the ingredient by its catalog name or its exact key.</summary>
    public static bool Sells(this GroceryStore store, string? catalogName, string key) =>
        store.Items.Contains(key, StringComparer.OrdinalIgnoreCase)
        || (catalogName is not null && store.Items.Contains(catalogName, StringComparer.OrdinalIgnoreCase));
}
