using ChefBot.Contracts;
using ChefBot.Utilities;

namespace ChefBot.ResourceAccess.Contracts.Messages;

/// <summary>Refuses work that belongs to a feature the household turned off.</summary>
public static class FeatureSettingsExtensions
{
    /// <summary>Lets AI work go on only while the AI tools are on.</summary>
    /// <exception cref="RuleViolationException">The AI tools are off.</exception>
    public static void RequireAiTools(this FeatureSettings features) => Require(features.AiTools, "The AI tools are");

    /// <summary>Lets the recipe feeds be used only while they are on.</summary>
    /// <exception cref="RuleViolationException">The recipe feeds are off.</exception>
    public static void RequireRecipeFeeds(this FeatureSettings features) => Require(features.RecipeFeeds, "Recipe feeds are");

    /// <summary>Lets the shopping list be sent only while to-do apps are on.</summary>
    /// <exception cref="RuleViolationException">To-do apps are off.</exception>
    public static void RequireToDoApps(this FeatureSettings features) => Require(features.ToDoApps, "To-do apps are");

    private static void Require(bool isOn, string subject) =>
        Rule.Require(isOn, $"{subject} turned off. Turn them on under Settings, Features.");
}
