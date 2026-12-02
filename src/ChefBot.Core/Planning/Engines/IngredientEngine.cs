using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.Utilities;

namespace ChefBot.Core.Planning.Engines;

/// <summary>
/// Turns ingredient names into pantry items and the ingredients of free-form meals, with the catalog.
/// Reads and saves nothing.
/// </summary>
internal sealed class IngredientEngine(IngredientCatalog catalog)
{
    /// <summary>A new pantry item, with its expiration estimated from the catalog's shelf life unless one is given.</summary>
    /// <param name="ingredient">What was bought.</param>
    /// <param name="quantity">How much, when known.</param>
    /// <param name="unit">The unit of <paramref name="quantity"/>.</param>
    /// <param name="purchasedOn">The purchase date.</param>
    /// <param name="expiresOn">The date on the package. When null, the catalog's shelf life is used.</param>
    public PantryItem ToPantryItem(IIngredientRef ingredient, decimal? quantity, string? unit, DateOnly purchasedOn, DateOnly? expiresOn)
    {
        var shelfLife = catalog.Get(ingredient.CatalogName)?.ShelfLifeDays;
        DateOnly? estimated = shelfLife is int days ? purchasedOn.AddDays(days) : null;

        return new PantryItem
        {
            Key = ingredient.Key,
            CatalogName = ingredient.CatalogName,
            DisplayName = ingredient.DisplayName,
            Quantity = quantity,
            Unit = Units.Normalize(unit),
            PurchasedOn = purchasedOn,
            ExpiresOn = expiresOn ?? estimated,
        };
    }

    /// <summary>A pantry item from a typed-in name such as "kale".</summary>
    public PantryItem ToPantryItem(string name, decimal? quantity, string? unit, DateOnly purchasedOn, DateOnly? expiresOn) =>
        ToPantryItem(catalog.Identify(name), quantity, unit, purchasedOn, expiresOn);

    /// <summary>The ingredients of a free-form meal, from their names. Blank names and repeats are dropped.</summary>
    public List<PlannedMealIngredient> ToMealIngredients(IEnumerable<string>? names) =>
        (names ?? [])
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => catalog.Identify(name))
            .DistinctBy(identity => identity.Key)
            .Select(identity => new PlannedMealIngredient
            {
                Key = identity.Key,
                CatalogName = identity.CatalogName,
                DisplayName = identity.DisplayName,
            })
            .ToList();
}
