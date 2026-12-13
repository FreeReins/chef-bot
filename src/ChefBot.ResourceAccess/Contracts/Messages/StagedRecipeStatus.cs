using System.Text.Json.Serialization;

namespace ChefBot.ResourceAccess.Contracts.Messages;

/// <summary>What became of a page a recipe feed linked to.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<StagedRecipeStatus>))]
public enum StagedRecipeStatus
{
    /// <summary>A recipe, waiting for someone to add it to the library or dismiss it.</summary>
    Waiting,

    /// <summary>Added to the library.</summary>
    Added,

    /// <summary>Someone chose not to add it.</summary>
    Dismissed,

    /// <summary>Not offered: the page had no recipe, the library already has one with its name, or ChefBot couldn't read the page.</summary>
    Skipped,
}
