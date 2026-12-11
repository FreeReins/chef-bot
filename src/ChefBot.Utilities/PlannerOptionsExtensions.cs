namespace ChefBot.Utilities;

public static class PlannerOptionsExtensions
{
    /// <summary>Fails fast on settings the planner can't work with.</summary>
    public static void Validate(this PlannerOptions options)
    {
        Rule.Require(options.DefaultServings > 0, "Planner DefaultServings must be positive.");
    }
}
