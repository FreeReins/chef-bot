using ChefBot.Contracts.Messages;

namespace ChefBot.Utilities;

public static class CatalogEntryExtensions
{
    extension(CatalogEntry entry)
    {
        /// <summary>Where in a store it is usually found, which the shopping list groups by: the area the file names, or the usual one for its group.</summary>
        public StoreArea Area => entry.ListedArea ?? entry.Group switch
        {
            IngredientGroup.Vegetable or IngredientGroup.Fruit or IngredientGroup.Herb => StoreArea.Produce,
            IngredientGroup.Protein => StoreArea.MeatAndSeafood,
            IngredientGroup.Dairy => StoreArea.DairyAndChilled,
            IngredientGroup.WholeGrain => StoreArea.GrainsAndPasta,
            IngredientGroup.Staple => StoreArea.SpicesAndBaking,
            _ => StoreArea.Other,
        };

        public bool IsFreshProduce => entry.Group is IngredientGroup.Vegetable or IngredientGroup.Fruit or IngredientGroup.Herb;
    }

    /// <summary>True, false, or null when the ingredient has no season.</summary>
    public static bool? IsInSeason(this CatalogEntry entry, int month) =>
        entry.SeasonMonths.Count == 0 ? null : entry.SeasonMonths.Contains(month);

    public static bool SpoilsWithin(this CatalogEntry entry, int days) => entry.ShelfLifeDays is int shelfLife && shelfLife <= days;
}
