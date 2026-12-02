namespace ChefBot.ResourceAccess;

/// <summary>
/// Just enough of a backup file to count what it holds. The records' fields are skipped, so
/// no entities or photo bytes are built. A list an older backup lacks reads as empty.
/// </summary>
internal sealed class BackupOutline
{
    public List<Counted> Recipes { get; init => field = value ?? []; } = [];

    public List<Counted> RecipeImageData { get; init => field = value ?? []; } = [];

    public List<PlanOutline> MealPlans { get; init => field = value ?? []; } = [];

    public List<Counted> PantryItems { get; init => field = value ?? []; } = [];

    public List<Counted> ManualShoppingItems { get; init => field = value ?? []; } = [];

    public List<Counted> Users { get; init => field = value ?? []; } = [];

    public List<Counted> GroceryStores { get; init => field = value ?? []; } = [];

    public List<Counted> PlanStyles { get; init => field = value ?? []; } = [];

    /// <summary>A meal plan in a backup, counted by its meals and shopping items.</summary>
    public sealed class PlanOutline
    {
        public List<Counted> Meals { get; init => field = value ?? []; } = [];

        public List<Counted> ShoppingItems { get; init => field = value ?? []; } = [];
    }

    /// <summary>One record in a backup, counted but not read.</summary>
    public sealed class Counted;
}
