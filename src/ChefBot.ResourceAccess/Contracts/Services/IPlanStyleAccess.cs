using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.ResourceAccess.Contracts.Services;

/// <summary>The household's own plan styles.</summary>
public interface IPlanStyleAccess
{
    /// <summary>The household's plan styles in their saved order. Empty when none are saved.</summary>
    Task<List<PlanStyle>> ListPlanStylesAsync(CancellationToken cancellationToken);

    /// <summary>Makes the saved plan styles exactly these, matched by id: others are removed.</summary>
    Task SavePlanStylesAsync(IReadOnlyList<PlanStyle> styles, CancellationToken cancellationToken);
}
