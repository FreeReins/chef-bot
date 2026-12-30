namespace ChefBot.Contracts.Messages;

/// <summary>Turns optional features on or off for the household. One left out, or null, stays as it is.</summary>
/// <param name="FoodWasteTips">Short ideas for using up, storing and composting food.</param>
/// <param name="CalendarFeed">The meal plan as a calendar feed. Off, its address stops answering, and works again once it is back on.</param>
/// <param name="RecipeFeeds">New recipes from sites the household follows. Off, no feed is checked.</param>
/// <param name="ReviewAfterCooking">Asking how a meal was once it is cooked.</param>
/// <param name="Cookbooks">Named groups of recipes.</param>
/// <param name="RecipeHealth">What recipes are missing, and how to tidy the library.</param>
/// <param name="Achievements">Badges, points and chef ranks. Off, they are still earned, but nothing announces them.</param>
/// <param name="AiTools">ChefBot's own AI models, and assistants signed in with an API token. Off, no model is asked and no token works.</param>
/// <param name="ToDoApps">Sending the shopping list to a to-do app.</param>
/// <param name="Notifications">Reminders sent to the webhook. The inbox stays.</param>
public sealed record FeaturesRequest(
    bool? FoodWasteTips = null,
    bool? CalendarFeed = null,
    bool? RecipeFeeds = null,
    bool? ReviewAfterCooking = null,
    bool? Cookbooks = null,
    bool? RecipeHealth = null,
    bool? Achievements = null,
    bool? AiTools = null,
    bool? ToDoApps = null,
    bool? Notifications = null);
