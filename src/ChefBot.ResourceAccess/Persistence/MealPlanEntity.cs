using Castaway;
using ChefBot.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.ResourceAccess.Persistence;

// PreserveReferences: meals that follow the same recipe share one RecipeEntity, so they share one Recipe too.
[MapsTo(typeof(MealPlan), PreserveReferences = true)]
internal sealed class MealPlanEntity
{
    public Guid Id { get; set; }

    public DateOnly WeekStart { get; set; }

    public PlanStatus Status { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public string StyleName { get; set; } = string.Empty;

    public bool LeftoverLunches { get; set; } = true;

    /// <summary>Backups made before plans had their own count are read as the old default of two.</summary>
    public int People { get; set; } = 2;

    public List<PlannedMealEntity> Meals { get; set; } = [];

    public List<ShoppingItemEntity> ShoppingItems { get; set; } = [];
}
