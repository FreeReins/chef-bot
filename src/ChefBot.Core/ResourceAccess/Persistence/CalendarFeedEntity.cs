using Castaway;
using ChefBot.Core.ResourceAccess.Contracts.Messages;

namespace ChefBot.Core.ResourceAccess.Persistence;

// Settings: one row, with Id 1.
[MapsTo(typeof(CalendarFeed))]
internal sealed class CalendarFeedEntity
{
    [MapIgnore]
    public int Id { get; set; } = 1;

    public string Token { get; set; } = string.Empty;

    public DateTimeOffset? CreatedAt { get; set; }
}
