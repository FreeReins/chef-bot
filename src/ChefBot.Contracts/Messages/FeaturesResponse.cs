namespace ChefBot.Contracts.Messages;

/// <summary>Which optional features the household has on.</summary>
/// <param name="FoodWasteTips">Short ideas for using up, storing and composting food.</param>
public sealed record FeaturesResponse(bool FoodWasteTips);
