using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;

namespace ChefBot.Core.Tests.Fakes;

/// <summary>The starter styles: just the planner's own Classic week unless a test adds more.</summary>
internal sealed class FakeKnownPlanStyles : IKnownPlanStyleAccess
{
    public List<PlanStyle> Rows { get; } = [PlanStyle.Classic()];

    public IReadOnlyList<PlanStyle> All() => Rows;
}
