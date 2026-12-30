namespace ChefBot.ResourceAccess.Contracts.Messages;

/// <summary>Which optional features the household has on. Each is on until someone turns it off.</summary>
public sealed class FeatureSettings
{
    /// <summary>Short ideas for using up, storing and composting food, in the pantry, on recipes and in cooking mode.</summary>
    public bool FoodWasteTips { get; set; } = true;
}
