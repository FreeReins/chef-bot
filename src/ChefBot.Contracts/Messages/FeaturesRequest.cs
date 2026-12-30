namespace ChefBot.Contracts.Messages;

/// <summary>Turns optional features on or off for the household. One left out, or null, stays as it is.</summary>
/// <param name="FoodWasteTips">Short ideas for using up, storing and composting food.</param>
public sealed record FeaturesRequest(bool? FoodWasteTips = null);
