namespace ChefBot.ResourceAccess.Contracts.Messages;

/// <summary>Which optional features the household has on. Each is on until someone turns it off.</summary>
public sealed class FeatureSettings
{
    /// <summary>Short ideas for using up, storing and composting food, in the pantry, on recipes and in cooking mode.</summary>
    public bool FoodWasteTips { get; set; } = true;

    /// <summary>The meal plan as a calendar feed. Off, its address stops answering, and works again once it is back on.</summary>
    public bool CalendarFeed { get; set; } = true;

    /// <summary>New recipes from sites the household follows. Off, no feed is checked.</summary>
    public bool RecipeFeeds { get; set; } = true;

    /// <summary>Asking how a meal was once it is cooked.</summary>
    public bool ReviewAfterCooking { get; set; } = true;

    /// <summary>Named groups of recipes.</summary>
    public bool Cookbooks { get; set; } = true;

    /// <summary>What recipes are missing, and how to tidy the library.</summary>
    public bool RecipeHealth { get; set; } = true;

    /// <summary>Badges, points and chef ranks. Off, they are still earned, but nothing announces them.</summary>
    public bool Achievements { get; set; } = true;

    /// <summary>ChefBot's own AI models, and assistants signed in with an API token. Off, no model is asked and no token works.</summary>
    public bool AiTools { get; set; } = true;

    /// <summary>Sending the shopping list to a to-do app.</summary>
    public bool ToDoApps { get; set; } = true;

    /// <summary>Reminders sent to the webhook. The inbox stays.</summary>
    public bool Notifications { get; set; } = true;
}
