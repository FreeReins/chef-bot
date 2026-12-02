using Castaway;
using ChefBot.Core.ResourceAccess.Contracts.Messages;

namespace ChefBot.Core.ResourceAccess.Persistence;

// Settings: one row, with Id 1.
[MapsTo(typeof(ScheduleState))]
internal sealed class ScheduleStateEntity
{
    [MapIgnore]
    public int Id { get; set; } = 1;

    public DateOnly? LastStagedWeek { get; set; }

    public DateTimeOffset? WeeklyDueAt { get; set; }
}
