namespace ChefBot.ResourceAccess.Contracts.Messages;

/// <summary>
/// A page a <see cref="RecipeFeed"/> linked to, and what became of it: a recipe waiting to be added or dismissed, or
/// one already dealt with, kept so the next check doesn't offer it again. Rows are forgotten once the feed stops
/// listing their page. Backups leave them out.
/// </summary>
public sealed class StagedRecipe
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    /// <summary>The feed that linked to the page.</summary>
    public Guid FeedId { get; set; }

    /// <summary>The page's address, as recipes keep it: without a <c>#fragment</c>.</summary>
    public string PageUrl { get; set; } = string.Empty;

    public StagedRecipeStatus Status { get; set; }

    /// <summary>The recipe read from the page; null when the page had none.</summary>
    public RecipeText? Recipe { get; set; }

    /// <summary>When the feed check read the page.</summary>
    public DateTimeOffset FoundAt { get; set; }
}
