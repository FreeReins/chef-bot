using ChefBot.Contracts;
using ChefBot.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.Utilities;

namespace ChefBot.Engines;

/// <summary>Which of the saved AI models does a task, and how a model is checked.</summary>
public sealed class AiModelEngine
{
    /// <summary>The model that does a task: the one chosen for it, or the default.</summary>
    /// <exception cref="RuleViolationException">No AI model is set up.</exception>
    public AiModel ModelFor(AiTask task, AiSettings settings) =>
        ModelOrNull(task, settings)
            .OrRuleViolation("This needs an AI model. An admin can set one up under Settings, AI assistants.");

    /// <summary>The model that does a task, or null when none is set up.</summary>
    public AiModel? ModelOrNull(AiTask task, AiSettings settings)
    {
        if (settings.Routes.FirstOrDefault(route => route.Task == task) is { } route
            && settings.Models.FirstOrDefault(model => model.Id == route.ModelId) is { } routed)
        {
            return routed;
        }

        return settings.Models.FirstOrDefault(model => model.IsDefault) ?? settings.Models.FirstOrDefault();
    }

    /// <summary>A short question that only checks a model is reachable and answers in JSON.</summary>
    public AiQuestion ConnectionCheck() => new(
        "You are checking that a connection works. Answer only with the JSON asked for.",
        "Set ok to true.",
        [],
        """{"type":"object","properties":{"ok":{"type":"boolean"}},"required":["ok"],"additionalProperties":false}""",
        "connection_check");
}
