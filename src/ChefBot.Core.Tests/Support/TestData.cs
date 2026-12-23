using ChefBot.Contracts.Messages;
using ChefBot.Operations.Engines;
using ChefBot.Planning.Engines;
using ChefBot.Planning.Engines.Contracts;
using ChefBot.Planning.Extensions;
using ChefBot.Recipes.Engines;
using ChefBot.Recipes.Engines.Transformation;
using ChefBot.Recipes.Engines.Transformation.Sites;
using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.Utilities;

namespace ChefBot.Core.Tests.Support;

/// <summary>A small catalog and recipe library shared by the tests, and the engines built on them.</summary>
internal static class TestData
{
    /// <summary>A Sunday in November: cabbage, kale and carrots are in season, tomatoes and basil are not.</summary>
    public static readonly DateOnly Sunday = new(2026, 11, 8);

    /// <summary>A Sunday in August: tomatoes and basil are in season, cabbage and kale are not.</summary>
    public static readonly DateOnly SummerSunday = new(2026, 8, 2);

    public static readonly IngredientCatalog Catalog = new(
    [
        Entry("cabbage", IngredientGroup.Vegetable, 14, season: [6, 7, 9, 10, 11, 12, 1, 2]),
        Entry("kale", IngredientGroup.Vegetable, 7, season: [5, 6, 9, 10, 11]),
        Entry("carrot", IngredientGroup.Vegetable, 28, season: [6, 7, 9, 10, 11, 12, 1, 2]),
        Entry("tomato", IngredientGroup.Vegetable, 7, season: [7, 8, 9]),
        Entry("winter squash", IngredientGroup.Vegetable, 60, aliases: ["butternut squash"], keepSpecific: true),
        Entry("apple", IngredientGroup.Fruit, 30, season: [8, 9, 10, 11, 12, 1, 2]),
        Entry("cilantro", IngredientGroup.Herb, 7, season: [5, 6, 9, 10]),
        Entry("basil", IngredientGroup.Herb, 5, season: [6, 7, 8, 9]),
        Entry("green onion", IngredientGroup.Herb, 10, aliases: ["scallion"]),
        Entry("onion", IngredientGroup.Herb, 45, aliases: ["shallot"], keepSpecific: true),
        Entry("lemon", IngredientGroup.Herb, 21, aliases: ["lemon juice", "lemon zest"], each: new(3m, "tbsp")),
        Entry("garlic", IngredientGroup.Herb, 60, each: new(1m, "tsp", "clove")),
        Entry("chicken", IngredientGroup.Protein, 2, aliases: ["chicken thigh", "chicken breast"]),
        Entry("beef", IngredientGroup.Protein, 2, aliases: ["stew meat"]),
        Entry("white fish", IngredientGroup.Protein, 2, aliases: ["cod"]),
        Entry("egg", IngredientGroup.Protein, 28, area: StoreArea.DairyAndChilled),
        Entry("brown rice", IngredientGroup.WholeGrain, 180),
        Entry("quinoa", IngredientGroup.WholeGrain, 365),
        Entry("tortilla", IngredientGroup.Other, 14, area: StoreArea.Bakery),
        Entry("oats", IngredientGroup.Other, 365, area: StoreArea.GrainsAndPasta),
        Entry("canned tomatoes", IngredientGroup.Other, 730, aliases: ["diced tomatoes"], area: StoreArea.CannedAndDry),
        Entry("chicken broth", IngredientGroup.Other, 365, area: StoreArea.CannedAndDry),
        Entry("salt", IngredientGroup.Staple, null, staple: true),
        Entry("water", IngredientGroup.Staple, null, staple: true, area: StoreArea.Drinks, neverBought: true),
    ]);

    public static readonly PlannerOptions Options = new();

    public static readonly SchemaRecipe Schema = new();

    // Registered in the same order as CoreRegistration: the specific Mealie backup before general JSON, and site
    // readers before the one for any site.
    public static readonly TransformationEngine Transformation =
        new(Catalog, [new MealieBackupFormat(), new JsonRecipeFormat(Schema)], [new BonAppetitPage(Schema), new SchemaOrgPage(Schema)]);

    public static readonly IngredientEngine Ingredients = new(Catalog);

    public static readonly PlanningEngine Planning = new(Catalog, Options);

    public static readonly MealPlacementEngine Placement = new();

    public static readonly ShoppingEngine Shopping = new(Catalog);

    public static readonly SuggestionEngine Suggestions = new(Catalog, Options);

    public static readonly NotificationEngine Notifications = new();

    public static readonly CalendarEngine Calendar = new();

    /// <summary>The day's reminders, with what the plan still needs worked out as Planning does it.</summary>
    public static IReadOnlyList<Notification> Daily(MealPlan? plan, IReadOnlyList<PantryItem> pantry, DateOnly day, int expiringSoonDays) =>
        Notifications.Daily(plan, pantry, day, expiringSoonDays, plan is null ? [] : Shopping.IngredientKeysStillNeeded(plan));

    public static readonly AchievementEngine Achievements = new();

    public static readonly Recipe Stew = NewRecipe("Slow Beef Stew", RecipeCourse.Main, true, "2 lb stew meat", "3 carrots", "1 tsp salt");
    public static readonly Recipe Tacos = NewRecipe("Slaw Fish Tacos", RecipeCourse.Main, false, "0.5 head cabbage", "1 bunch cilantro", "1 lb cod", "8 tortillas");
    public static readonly Recipe Bowls = NewRecipe("Chicken Cabbage Bowls", RecipeCourse.Main, false, "0.5 head cabbage", "0.5 bunch cilantro", "1 lb chicken thigh", "2 cups brown rice");
    public static readonly Recipe Soup = NewRecipe("Kale Soup", RecipeCourse.Main, false, "1 bunch kale", "4 cups chicken broth");
    public static readonly Recipe Caprese = NewRecipe("Summer Caprese", RecipeCourse.Main, false, "4 tomatoes", "1 bunch basil");
    public static readonly Recipe TomatoSalad = NewRecipe("Tomato Basil Salad", RecipeCourse.Main, false, "2 tomatoes", "1 bunch basil");

    public static readonly IReadOnlyList<Recipe> Library =
    [
        Stew, Tacos, Bowls, Soup, Caprese, TomatoSalad,
        NewRecipe("Oatmeal", RecipeCourse.Breakfast, false, "2 cups oats", "2 apples"),
        NewRecipe("Egg Scramble", RecipeCourse.Breakfast, false, "6 eggs", "0.5 bunch kale"),
        NewRecipe("Apple Slices", RecipeCourse.Snack, false, "2 apples"),
        NewRecipe("Carrot Sticks", RecipeCourse.Snack, false, "3 carrots"),
        NewRecipe("Kale Chips", RecipeCourse.Snack, false, "1 bunch kale"),
        NewRecipe("Baked Apples", RecipeCourse.Sweet, false, "4 apples"),
    ];

    public static Recipe NewRecipe(string name, RecipeCourse course, bool slowCooker, params string[] ingredients) => new()
    {
        Name = name,
        Course = course,
        IsSlowCooker = slowCooker,
        Servings = 4,
        Ingredients = Transformation.FromLines(ingredients),
    };

    /// <summary>A week planned as <c>PlanManager</c> plans one: the meals, then the leftover lunches.</summary>
    public static PlanDraft Plan(PlanRequest request) => Placement.AddLeftoverLunches(Planning.Plan(request), request.MaxLeftoverDays);

    public static PlanDraft PlanWeek(DateOnly weekStart, PantrySnapshot? pantry = null, IReadOnlyList<Recipe>? recipes = null) =>
        Plan(new PlanRequest(
            weekStart, recipes ?? Library, new HashSet<Guid>(), pantry ?? PantrySnapshot.Empty, DateTimeOffset.UnixEpoch));

    /// <summary>A meal cooking <paramref name="recipe"/>.</summary>
    public static PlannedMeal Meal(Recipe recipe, MealSlot slot, DateOnly? date, int portions) => new()
    {
        Slot = slot,
        Date = date,
        Recipe = recipe,
        RecipeId = recipe.Id,
        Title = recipe.Name,
        Portions = portions,
    };

    /// <summary>A pantry item bought on <see cref="Sunday"/>.</summary>
    public static PantryItem Stocked(string name, decimal? quantity = null, string unit = "", DateOnly? expiresOn = null) =>
        Ingredients.ToPantryItem(name, quantity, unit, Sunday, expiresOn);

    public static PantrySnapshot PantryOf(params PantryItem[] items) => items.ToPantrySnapshot(Sunday, AdvancedSettings.DefaultExpiringSoonDays);

    public static List<PlannedMeal> Dinners(MealPlan plan) =>
        plan.Meals.Where(meal => meal.Slot == MealSlot.Dinner).OrderBy(meal => meal.Date).ToList();

    /// <summary>The exception <paramref name="action"/> threw, or null when it didn't throw one of that type.</summary>
    public static async Task<TException?> Caught<TException>(Func<Task> action)
        where TException : Exception
    {
        try
        {
            await action();
            return null;
        }
        catch (TException exception)
        {
            return exception;
        }
    }

    private static CatalogEntry Entry(
        string name, IngredientGroup group, int? shelfLife,
        int[]? season = null, string[]? aliases = null, bool staple = false, bool keepSpecific = false,
        StoreArea? area = null, CatalogSize? each = null, bool neverBought = false) => new()
    {
        Name = name,
        Group = group,
        ShelfLifeDays = shelfLife,
        SeasonMonths = season ?? [],
        Aliases = aliases ?? [],
        PantryStaple = staple,
        NeverBought = neverBought,
        KeepSpecificName = keepSpecific,
        ListedArea = area,
        Each = each,
    };
}
