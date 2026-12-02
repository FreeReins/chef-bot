using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.ResourceAccess.Contracts.Services;

/// <summary>The starter plan styles offered when choosing how to plan a week.</summary>
public interface IKnownPlanStyleAccess
{
    IReadOnlyList<PlanStyle> All();
}
