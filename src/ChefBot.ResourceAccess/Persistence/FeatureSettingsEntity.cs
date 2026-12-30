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

    public bool CalendarFeed { get; set; } = true;

    public bool RecipeFeeds { get; set; } = true;

    public bool ReviewAfterCooking { get; set; } = true;

    public bool Cookbooks { get; set; } = true;

    public bool RecipeHealth { get; set; } = true;

    public bool Achievements { get; set; } = true;

    public bool AiTools { get; set; } = true;

    public bool ToDoApps { get; set; } = true;

    public bool Notifications { get; set; } = true;
}
