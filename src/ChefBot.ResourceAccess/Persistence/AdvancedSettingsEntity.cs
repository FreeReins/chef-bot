using Castaway;
using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.ResourceAccess.Persistence;

// Settings: one row, with Id 1.
[MapsTo(typeof(AdvancedSettings))]
internal sealed class AdvancedSettingsEntity
{
    [MapIgnore]
    public int Id { get; set; } = 1;

    public int AvoidRepeatDays { get; set; }

    public int ExpiringSoonDays { get; set; }

    public int PerishableWithinDays { get; set; }

    [MapFrom("Words.BreakfastWords")]
    public List<string> BreakfastWords { get; set; } = [];

    [MapFrom("Words.SnackWords")]
    public List<string> SnackWords { get; set; } = [];

    [MapFrom("Words.SweetWords")]
    public List<string> SweetWords { get; set; } = [];

    [MapFrom("Words.DrinkWords")]
    public List<string> DrinkWords { get; set; } = [];

    [MapFrom("Words.SlowCookerWords")]
    public List<string> SlowCookerWords { get; set; } = [];

    [MapFrom("Words.NotAMealWords")]
    public List<string> NotAMealWords { get; set; } = [];

    [MapFrom("Words.MainWords")]
    public List<string> MainWords { get; set; } = [];
}
