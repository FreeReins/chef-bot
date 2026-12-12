using ChefBot.Contracts;
using ChefBot.Contracts.Messages;
using ChefBot.Utilities;

namespace ChefBot.ResourceAccess.Contracts.Messages;

/// <summary>Which of the saved AI models does a task.</summary>
public static class AiSettingsExtensions
{
    /// <summary>The model that does a task: the one chosen for it, or the default.</summary>
    /// <exception cref="RuleViolationException">No AI model is set up.</exception>
    public static AiModel ModelFor(this AiSettings settings, AiTask task) =>
        settings.ModelOrNull(task)
            .OrRuleViolation("This needs an AI model. An admin can set one up under Settings, AI assistants.");

    /// <summary>The model that does a task: the one chosen for it, else the default, else the first; null when none is set up.</summary>
    public static AiModel? ModelOrNull(this AiSettings settings, AiTask task)
    {
        if (settings.Routes.FirstOrDefault(route => route.Task == task) is { } route
            && settings.Models.FirstOrDefault(model => model.Id == route.ModelId) is { } routed)
        {
            return routed;
        }

        return settings.Models.FirstOrDefault(model => model.IsDefault) ?? settings.Models.FirstOrDefault();
    }
}
