using Castaway;
using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.ResourceAccess.Persistence;

// Settings: one row, with Id 1. A new feature's column starts as true, here and in its migration, so it is on.
[MapsTo(typeof(FeatureSettings))]
internal sealed class FeatureSettingsEntity
{
    [MapIgnore]
    public int Id { get; set; } = 1;

    public bool FoodWasteTips { get; set; } = true;
}
