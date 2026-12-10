using ChefBot.Contracts.Messages;
using ChefBot.Engines;
using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.Utilities;

namespace ChefBot.Planning.Mapping;

/// <summary>
/// Turns shopping amounts, hand-added items, pantry items, grocery stores and to-do apps into responses, and store
/// and to-do app requests into what is saved.
/// </summary>
internal static class ShoppingMapping
{
    public static IReadOnlyList<AmountResponse> ToResponse(this IEnumerable<ShoppingAmount> amounts) =>
        amounts.Select(amount => new AmountResponse(amount.Quantity, amount.Unit)).ToList();

    /// <summary>A hand-added shopping item, with the store it is bought at.</summary>
    public static ManualShoppingItemResponse ToResponse(this ManualShoppingItem item, string store, IngredientCatalog catalog) => new(
        item.Id,
        item.DisplayName,
        item.Quantity,
        item.Unit,
        store,
        catalog.Get(item.CatalogName)?.Group ?? IngredientGroup.Other,
        catalog.Get(item.CatalogName)?.Area ?? StoreArea.Other,
        item.ExtraAmounts.ToResponse(),
        item.OrInstead());

    public static PantryItemResponse ToResponse(this PantryItem item, DateOnly today, int expiringSoonDays, IngredientCatalog catalog) => new(
        item.Id,
        item.DisplayName,
        item.Quantity,
        item.Unit,
        item.PurchasedOn,
        item.ExpiresOn,
        item.DaysLeft(today),
        item.FreshnessOn(today, expiringSoonDays),
        catalog.Get(item.CatalogName)?.Group);

    public static GroceryStoreDetails ToResponse(this GroceryStore store) =>
        new(store.Name, store.IsMain, [.. store.Items], store.SeasonalProduce, [.. store.Months]);

    public static KnownGroceryStore ToResponse(this KnownStore store) =>
        new(store.Name, store.Kind, store.Description, store.Items, store.SeasonalProduce, store.Months);

    /// <summary>
    /// The stores to save for a checked request, in its order. A store keeps its id when one with the same name is
    /// already saved. Item names are tidied the way ingredient names are, and months only count for seasonal stores.
    /// </summary>
    public static List<GroceryStore> ToStores(this IReadOnlyList<GroceryStoreDetails> details, IReadOnlyList<GroceryStore> current) =>
        details.Select((store, index) =>
        {
            var name = store.Name.Trim();
            List<int> months = [];
            if (store.SeasonalProduce)
            {
                months = (store.Months ?? []).Distinct().Order().ToList();
            }

            return new GroceryStore
            {
                Id = current.FirstOrDefault(saved => string.Equals(saved.Name, name, StringComparison.OrdinalIgnoreCase))?.Id ?? Guid.CreateVersion7(),
                Name = name,
                IsMain = store.IsMain,
                Position = index,
                Items = (store.Items ?? []).Select(TextNormalizer.Normalize).Where(item => item.Length > 0).Distinct().ToList(),
                SeasonalProduce = store.SeasonalProduce,
                Months = months,
            };
        }).ToList();

    /// <summary>
    /// The to-do apps to save, from their drafts: a saved one keeps its id and, when no new token is given, its token.
    /// Todoist needs no address, so none is kept for it.
    /// </summary>
    public static List<ShoppingTarget> ToShoppingTargets(this IReadOnlyList<ShoppingTargetDraft> drafts, IReadOnlyList<ShoppingTarget> current) =>
        drafts.Select((draft, index) =>
        {
            var saved = current.FirstOrDefault(target => target.Id == draft.Id);
            return new ShoppingTarget
            {
                Id = saved?.Id ?? Guid.CreateVersion7(),
                Name = draft.Name.Trim(),
                Kind = draft.Kind,
                Url = draft.Kind == ShoppingTargetKind.Todoist ? string.Empty : draft.Url?.Trim() ?? string.Empty,
                Token = draft.Token?.Trim() ?? saved?.Token ?? string.Empty,
                List = draft.Kind == ShoppingTargetKind.Webhook ? string.Empty : draft.List?.Trim() ?? string.Empty,
                Position = index,
            };
        }).ToList();

    public static ShoppingTargetResponse ToResponse(this ShoppingTarget target) =>
        new(target.Id, target.Name, target.Kind, target.Url, target.List, target.Token.Length > 0);
}
