using System.Globalization;
using ChefBot.Contracts.Messages;
using ChefBot.Planning.Engines.Contracts;
using ChefBot.Planning.Extensions;
using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.Utilities;

namespace ChefBot.Planning.Engines;

/// <summary>
/// Works out shopping and stock: the shopping list for the meals still to be cooked, the ingredients view, and
/// what cooking a meal takes out of the pantry. Reads and saves nothing.
/// </summary>
internal sealed class ShoppingEngine(IngredientCatalog catalog)
{
    /// <summary>
    /// Totals each ingredient, subtracts usable pantry stock and picks a store from
    /// <paramref name="stores"/>. With no stores every item's store is empty. What is never bought, such as water, is
    /// left off. A staple, such as salt, is listed without an amount when the pantry is short of it.
    /// </summary>
    public ShoppingDraft BuildList(MealPlan plan, PantrySnapshot pantry, IReadOnlyList<GroceryStore> stores)
    {
        var covered = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        var items = new List<ShoppingItem>();
        var needed = Requirements(plan.Meals).Where(requirement => catalog.Get(requirement.Ingredient.CatalogName)?.NeverBought != true);
        foreach (var group in needed.GroupBy(requirement => requirement.Ingredient.Key))
        {
            var ingredient = group.First().Ingredient;
            var entry = catalog.Get(ingredient.CatalogName);

            var (wanted, unit, extra) = AmountTotals.Combine(
                entry, ingredient, group.Select(requirement => (requirement.Quantity, requirement.Unit)).ToList());

            var (isCovered, toBuy) = SubtractPantry(entry, ingredient, pantry.WithKey(ingredient.Key), wanted, unit);
            if (isCovered)
            {
                covered.Add(ingredient.DisplayName);
                continue;
            }

            if (entry?.PantryStaple == true)
            {
                // A staple is bought by the jar or bottle, not by the teaspoon.
                (toBuy, unit, extra) = (null, string.Empty, []);
            }
            else if (toBuy is decimal amount)
            {
                (toBuy, unit) = amount.ToReadableAmount(unit);
            }

            items.Add(new ShoppingItem
            {
                Key = ingredient.Key,
                CatalogName = ingredient.CatalogName,
                DisplayName = ingredient.DisplayName,
                Quantity = toBuy,
                Unit = unit,
                ExtraAmounts = extra,
                Store = StoreFor(ingredient, plan.WeekStart.Month, stores),
                IsOptional = group.All(requirement => requirement.IsOptional),
            });
        }

        var ordered = items
            .OrderBy(item => item.Store, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new ShoppingDraft(ordered, covered.ToList());
    }

    /// <summary>The catalog ingredients that can go on a list, by name: all but those never bought. A store can sell these.</summary>
    public IReadOnlyList<string> BuyableIngredients() =>
        catalog.Entries.Where(entry => !entry.NeverBought).Select(entry => entry.Name).Order(StringComparer.Ordinal).ToList();

    /// <summary>
    /// Replaces everything still to buy with the new list. Purchased items are history and stay. An ingredient that was
    /// already to buy keeps its item's id, so a page showing the list can still tick it off.
    /// </summary>
    public void ApplyList(MealPlan plan, ShoppingDraft draft)
    {
        var open = plan.ShoppingItems.Where(item => !item.IsPurchased).ToLookup(item => item.Key, StringComparer.Ordinal);
        foreach (var item in draft.Items)
        {
            if (open[item.Key].FirstOrDefault() is { } existing)
            {
                item.Id = existing.Id;
            }
        }

        plan.ShoppingItems.RemoveAll(item => !item.IsPurchased);
        plan.ShoppingItems.AddRange(draft.Items);
    }

    /// <summary>
    /// Puts something typed in on the hand-added list. When the same ingredient is already there, that line grows
    /// instead of a second one appearing: amounts that measure the same thing are added (tbsp and cup, oz and lb, a
    /// lemon and its juice), and any other amount is kept beside them. Returns the line to save.
    /// </summary>
    public ManualShoppingItem AddToList(
        IReadOnlyList<ManualShoppingItem> list, IIngredientRef ingredient, decimal? quantity, string unit, DateOnly today)
    {
        if (list.FirstOrDefault(item => item.Key == ingredient.Key) is { } existing)
        {
            var amounts = existing.ExtraAmounts
                .Select(amount => ((decimal?)amount.Quantity, amount.Unit))
                .Prepend((existing.Quantity, existing.Unit))
                .Append((quantity, unit))
                .ToList();
            (existing.Quantity, existing.Unit, existing.ExtraAmounts) = AmountTotals.Combine(catalog.Get(existing.CatalogName), existing, amounts);
            return existing;
        }

        var (combined, combinedUnit, extra) = AmountTotals.Combine(catalog.Get(ingredient.CatalogName), ingredient, [(quantity, unit)]);
        return new ManualShoppingItem
        {
            Key = ingredient.Key,
            CatalogName = ingredient.CatalogName,
            DisplayName = ingredient.DisplayName,
            Quantity = combined,
            Unit = combinedUnit,
            ExtraAmounts = extra,
            AddedOn = today,
        };
    }

    /// <summary>
    /// Where to buy an ingredient: the first store that lists it, else a seasonal store for in-season produce during
    /// its months, else the main store. Empty when none of those apply.
    /// </summary>
    public string StoreFor(IIngredientRef ingredient, int month, IReadOnlyList<GroceryStore> stores)
    {
        if (stores.FirstOrDefault(store => store.Sells(ingredient.CatalogName, ingredient.Key)) is { } listed)
        {
            return listed.Name;
        }

        var entry = catalog.Get(ingredient.CatalogName);
        if (entry is { IsFreshProduce: true } && entry.IsInSeason(month) == true
            && stores.FirstOrDefault(store => store.SeasonalProduce && store.Months.Contains(month)) is { } market)
        {
            return market.Name;
        }

        return stores.FirstOrDefault(store => store.IsMain)?.Name ?? string.Empty;
    }

    /// <summary>
    /// Sends an ingredient to <paramref name="target"/> from now on: takes it off every store's items, then adds it to
    /// the target's. A null target leaves it to the seasonal and main stores. Changes <paramref name="stores"/> in place.
    /// </summary>
    public void SendTo(IReadOnlyList<GroceryStore> stores, IIngredientRef ingredient, GroceryStore? target)
    {
        foreach (var store in stores)
        {
            store.Items.RemoveAll(item =>
                string.Equals(item, ingredient.Key, StringComparison.OrdinalIgnoreCase)
                || string.Equals(item, ingredient.CatalogName, StringComparison.OrdinalIgnoreCase));
        }

        target?.Items.Add(ingredient.CatalogName ?? ingredient.Key);
    }

    /// <summary>The ingredients view: what each meal needs, where it comes from, and what the pantry holds.</summary>
    public IngredientOverview BuildOverview(MealPlan plan, IReadOnlyList<PantryItem> pantryItems, DateOnly today, int expiringSoonDays)
    {
        var pantry = pantryItems.ToPantrySnapshot(today, expiringSoonDays);
        var lines = new List<OverviewLine>();
        var mealsByKey = new Dictionary<string, IReadOnlyList<PlannedMeal>>(StringComparer.Ordinal);

        foreach (var group in Requirements(plan.Meals).GroupBy(requirement => requirement.Ingredient.Key))
        {
            mealsByKey[group.Key] = group
                .SelectMany(requirement => requirement.Meals)
                .DistinctBy(meal => meal.Id)
                .OrderBy(meal => meal.Date ?? DateOnly.MaxValue)
                .ThenBy(meal => meal.Slot)
                .ToList();
            lines.AddRange(LinesFor(plan, pantry, group.ToList()));
        }

        var pantryLines = pantryItems
            .OrderBy(item => item.ExpiresOn ?? DateOnly.MaxValue)
            .ThenBy(item => item.DisplayName, StringComparer.OrdinalIgnoreCase)
            .Select(item => new PantryLine(item, mealsByKey.GetValueOrDefault(item.Key) ?? []))
            .ToList();

        var ordered = lines
            .OrderBy(line => line.Status)
            .ThenBy(line => line.Store ?? string.Empty, StringComparer.OrdinalIgnoreCase)
            .ThenBy(line => line.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new IngredientOverview(ordered, pantryLines);
    }

    /// <summary>
    /// Takes what a cooked meal used out of the pantry, oldest first. Only items whose amount and unit can be
    /// compared with the recipe (the same unit, one it converts to, or whole items the catalog knows the size of, as
    /// when 1 tbsp of zest comes from a lemon) are touched; anything else is left for a person to update. Whole items
    /// the meal partly used count as used, once for the whole meal: its juice and zest come from the same lemon.
    /// Changes the quantities of <paramref name="pantry"/> in place.
    /// </summary>
    /// <returns>The items that ran out and should be removed.</returns>
    public IReadOnlyList<PantryItem> DeductCooked(IReadOnlyCollection<PantryItem> pantry, PlannedMeal meal)
    {
        // What each touched item held before, and whether it counts whole items.
        var touched = new Dictionary<PantryItem, (decimal Before, bool IsWhole)>();
        foreach (var use in Requirements([meal]))
        {
            var entry = catalog.Get(use.Ingredient.CatalogName);

            // What is still to take, in the recipe's unit.
            var remaining = use.Quantity ?? 0m;
            var matches = pantry
                .Where(item => item.Quantity > 0m && item.Key == use.Ingredient.Key
                    && AmountTotals.TryConvert(entry, use.Ingredient, 1m, use.Unit, item.Unit, out _))
                .OrderBy(item => item.ExpiresOn ?? DateOnly.MaxValue)
                .ToList();

            foreach (var item in matches)
            {
                if (remaining <= 0m)
                {
                    break;
                }

                AmountTotals.TryConvert(entry, use.Ingredient, remaining, use.Unit, item.Unit, out var wanted);
                var taken = Math.Min(item.Quantity!.Value, wanted);
                touched.TryAdd(item, (item.Quantity.Value, AmountTotals.IsWholeItems(entry, use.Ingredient, item.Unit)));
                item.Quantity -= taken;
                remaining = AmountTotals.TryConvert(entry, use.Ingredient, wanted - taken, item.Unit, use.Unit, out var left) ? left : 0m;
            }
        }

        foreach (var (item, (before, _)) in touched.Where(pair => pair.Value.IsWhole))
        {
            item.Quantity = Math.Max(0m, before - Math.Ceiling(before - item.Quantity!.Value));
        }

        return touched.Keys.Where(item => item.Quantity <= 0m).ToList();
    }

    private IEnumerable<OverviewLine> LinesFor(MealPlan plan, PantrySnapshot pantry, IReadOnlyList<RequiredIngredient> uses)
    {
        var ingredient = uses[0].Ingredient;
        var usedIn = uses.Select(use => use.UsedIn).Distinct().ToList();
        var optional = uses.All(use => use.IsOptional);

        var entry = catalog.Get(ingredient.CatalogName);

        OverviewLine Line(string name, IngredientStatus status, decimal? quantity = null, string unit = "",
            string? store = null, DateOnly? expiresOn = null, Guid? shoppingItemId = null, IReadOnlyList<ShoppingAmount>? extra = null) =>
            new(name, status, quantity, unit, store, entry?.Group ?? IngredientGroup.Other, expiresOn, optional, usedIn, shoppingItemId,
                entry?.Area ?? StoreArea.Other, extra ?? [], ingredient.OrInstead());

        var listed = plan.ShoppingItems.Where(item => item.Key == ingredient.Key).ToList();
        var open = listed.Where(item => !item.IsPurchased).ToList();
        foreach (var item in open)
        {
            yield return Line(
                item.DisplayName, IngredientStatus.ToBuy, item.Quantity, item.Unit, item.Store, shoppingItemId: item.Id, extra: item.ExtraAmounts);
        }

        var onHand = pantry.WithKey(ingredient.Key);
        if (onHand.Count > 0)
        {
            yield return Line(ingredient.DisplayName, IngredientStatus.InPantry, expiresOn: onHand.Min(item => item.ExpiresOn));
        }
        else if (open.Count == 0 && listed.Count > 0)
        {
            // Bought for this plan, but no longer in the pantry.
            yield return Line(ingredient.DisplayName, IngredientStatus.Purchased);
        }
    }

    /// <summary>
    /// Compares what is wanted with what is on hand, converting between units that measure the same thing. When
    /// amounts can't be compared (no amount, or units such as cups and pounds) having some is taken to be enough.
    /// </summary>
    private static (bool IsCovered, decimal? ToBuy) SubtractPantry(
        CatalogEntry? entry, IIngredientRef ingredient, IReadOnlyList<PantryItem> onHand, decimal? wanted, string unit)
    {
        if (onHand.Count == 0)
        {
            return (false, wanted);
        }

        var have = 0m;
        foreach (var item in onHand)
        {
            if (wanted is null || item.Quantity is null
                || !AmountTotals.TryConvert(entry, ingredient, item.Quantity.Value, item.Unit, unit, out var converted))
            {
                return (true, null);
            }

            have += converted;
        }

        var remaining = wanted!.Value - have;
        return remaining <= 0m ? (true, null) : (false, remaining);
    }

    /// <summary>
    /// What is left to buy as to-do items, by store (those with none last) and then by name: "fish fillets, 600 g",
    /// described as "Corner Market · For Slaw Fish Tacos · Optional".
    /// </summary>
    public IReadOnlyList<ToDoItem> ToDoItems(IEnumerable<OverviewLine> toBuy) =>
        toBuy
            .OrderBy(line => string.IsNullOrEmpty(line.Store))
            .ThenBy(line => line.Store ?? string.Empty, StringComparer.OrdinalIgnoreCase)
            .ThenBy(line => line.Name, StringComparer.OrdinalIgnoreCase)
            .Select(line =>
            {
                var amounts = line.ExtraAmounts
                    .Select(extra => Amount(extra.Quantity, extra.Unit))
                    .Prepend(line.Quantity is decimal quantity ? Amount(quantity, line.Unit) : null)
                    .OfType<string>()
                    .ToList();
                var amount = amounts.Count > 0 ? string.Join(" + ", amounts) : null;
                var notes = new[]
                {
                    line.OrInstead is { } kind ? $"Or {kind}" : null,
                    line.Store,
                    line.UsedIn.Count > 0 ? $"For {string.Join(", ", line.UsedIn)}" : null,
                    line.IsOptional ? "Optional" : null,
                }.Where(note => !string.IsNullOrEmpty(note)).ToList();
                return new ToDoItem(amount is null ? line.Name : $"{line.Name}, {amount}", notes.Count > 0 ? string.Join(" · ", notes) : null);
            })
            .ToList();

    private static string Amount(decimal quantity, string unit) =>
        string.Join(' ', new[] { quantity.ToString("0.##", CultureInfo.InvariantCulture), unit }.Where(part => part.Length > 0));

    /// <summary>The catalog keys of the ingredients a plan's meals still to be cooked need, each once.</summary>
    public IReadOnlyList<string> IngredientKeysStillNeeded(MealPlan plan) =>
        Requirements(plan.Meals).Select(need => need.Ingredient.Key).Distinct(StringComparer.Ordinal).ToList();

    /// <summary>
    /// Ingredients for the meals still to be cooked, scaled to their portions. Leftovers need nothing: their dinner
    /// covers them.
    /// </summary>
    public IReadOnlyList<RequiredIngredient> Requirements(IEnumerable<PlannedMeal> meals)
    {
        var toCook = meals.Where(meal => meal.Status == MealStatus.Planned && !meal.IsLeftover).ToList();
        var required = new List<RequiredIngredient>();

        // A recipe planned more than once is scaled once, from its total portions.
        foreach (var batch in toCook.Where(meal => meal.Recipe is not null).GroupBy(meal => meal.Recipe!.Id))
        {
            var recipe = batch.First().Recipe!;
            var batchMeals = batch.ToList();
            var scale = Scale(batchMeals, recipe.Servings);
            var optional = batchMeals.All(meal => meal.IsOptional);
            required.AddRange(recipe.Ingredients
                .OrderBy(ingredient => ingredient.Position)
                .Select(ingredient => new RequiredIngredient(ingredient, ingredient.Quantity * scale, ingredient.Unit, optional, recipe.Name, batchMeals)));
        }

        foreach (var meal in toCook.Where(m => m.Recipe is null))
        {
            required.AddRange(meal.CustomIngredients
                .Select(ingredient => new RequiredIngredient(ingredient, null, string.Empty, meal.IsOptional, meal.Title, [meal])));
        }

        return required;
    }

    /// <summary>
    /// How many times to multiply a recipe, rounded up to the nearest half batch.
    /// Meals with zero portions count as one batch each.
    /// </summary>
    private static decimal Scale(IReadOnlyCollection<PlannedMeal> meals, decimal servings)
    {
        var portions = meals.Sum(meal => meal.Portions);
        if (portions <= 0)
        {
            return meals.Count;
        }

        return Math.Ceiling(portions / Math.Max(servings, 1m) * 2m) / 2m;
    }
}
