namespace ChefBot.Api.Live;

/// <summary>The topics <see cref="LiveUpdates"/> sends, each matching what one part of the page loads.</summary>
public static class LiveTopics
{
    /// <summary>The week's plan, its meals and its shopping list.</summary>
    public const string Plan = "plan";

    /// <summary>The shopping added by hand.</summary>
    public const string Shopping = "shopping";

    /// <summary>The pantry.</summary>
    public const string Pantry = "pantry";

    /// <summary>The recipe library, including a recipe's photos, and the recipes feeds found and the feeds themselves.</summary>
    public const string Recipes = "recipes";

    /// <summary>The kitchen achievements, including ones not seen yet.</summary>
    public const string Achievements = "achievements";

    /// <summary>The backups list, after a backup finished.</summary>
    public const string Backups = "backups";

    /// <summary>The food history.</summary>
    public const string History = "history";

    /// <summary>
    /// Someone's inbox, the messages behind the bell. Sent to every page; each page loads only its own person's
    /// inbox, so a page whose inbox didn't change loads the same list again.
    /// </summary>
    public const string Inbox = "inbox";

    /// <summary>The running version and how the Windows updater's last update went.</summary>
    public const string Version = "version";
}
