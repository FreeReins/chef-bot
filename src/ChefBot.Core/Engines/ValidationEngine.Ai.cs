using ChefBot.Core.Managers.Contracts;
using ChefBot.Core.Managers.Contracts.Messages;
using ChefBot.Core.ResourceAccess.Contracts.Messages;
using ChefBot.Core.Utilities;

namespace ChefBot.Core.Engines;

/// <content>Checks on the AI models and which does what.</content>
internal sealed partial class ValidationEngine
{
    private const int MaxAiModels = 10;

    private const int MaxAiModelName = 60;

    /// <summary>
    /// Checks the AI models to save: each has its own name and a model id, an OpenAI-compatible one has an address, an
    /// Anthropic one has an API key (a new one, or one already saved for it in <paramref name="current"/>), one of them
    /// is the default, and every task names one of them.
    /// </summary>
    /// <exception cref="RuleViolationException">Something is missing or doesn't match.</exception>
    public static AiSettingsRequest Ai(AiSettingsRequest request, AiSettings current)
    {
        var models = request.Models ?? [];
        Rule.Require(models.Count <= MaxAiModels, $"Keep to {MaxAiModels} AI models or fewer.");

        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var model in models)
        {
            var name = model.Name?.Trim() ?? string.Empty;
            Rule.Require(name.Length != 0, "Every AI model needs a name, such as Claude.");

            Rule.Require(name.Length <= MaxAiModelName, $"Keep AI model names to {MaxAiModelName} characters or fewer.");

            Rule.Require(names.Add(name), $"There are two AI models called {name}. Give each its own name.");

            Rule.Require(
                Enum.IsDefined(model.Provider),
                $"Choose how ChefBot talks to {name}: Anthropic, or an OpenAI-compatible service.");

            Rule.Require(!string.IsNullOrWhiteSpace(model.Model), $"Enter which model {name} is, such as claude-opus-5-5 or qwen2.5vl.");

            var endpoint = model.Endpoint?.Trim() ?? string.Empty;
            Rule.Require(
                model.Provider != AiProvider.OpenAiCompatible || WebAddress.IsHttp(endpoint),
                $"Enter the address {name} is reached at, ending in /v1, such as http://ollama.local:11434/v1.");

            Rule.Require(
                model.Provider != AiProvider.Anthropic || endpoint.Length == 0 || WebAddress.IsHttp(endpoint),
                $"The address for {name} must be a full http or https address, or empty to use Anthropic's own.");

            var hasKey = model.ApiKey is { } key
                ? key.Trim().Length > 0
                : current.Models.Any(saved => saved.Id == model.Id && saved.ApiKey.Length > 0);
            Rule.Require(
                model.Provider != AiProvider.Anthropic || hasKey,
                $"Enter an API key for {name}. Make one in the Claude Console, under API keys.");
        }

        Rule.Require(
            models.Count == 0 || names.Contains(request.DefaultModel?.Trim() ?? string.Empty),
            "Choose which AI model is the default.");

        foreach (var choice in request.Tasks ?? [])
        {
            Rule.Require(Enum.IsDefined(choice.Task), "One of the tasks isn't one ChefBot knows. Reload the page and try again.");

            var chosen = choice.Model?.Trim() ?? string.Empty;
            Rule.Require(
                chosen.Length == 0 || names.Contains(chosen),
                $"There is no AI model called {chosen} for {AiTasks.Label(choice.Task)}. Choose one of the models above.");
        }

        return request;
    }

    /// <summary>The model that does a task: the one chosen for it, or the default.</summary>
    /// <exception cref="RuleViolationException">No AI model is set up.</exception>
    public static AiModel AiModelFor(AiTask task, AiSettings settings) =>
        AiModelOrNull(task, settings)
            .OrRuleViolation("This needs an AI model. An admin can set one up under Settings, AI assistants.");

    /// <summary>The model that does a task, or null when none is set up.</summary>
    public static AiModel? AiModelOrNull(AiTask task, AiSettings settings) =>
        settings.Routes.FirstOrDefault(route => route.Task == task) is { } route
        && settings.Models.FirstOrDefault(model => model.Id == route.ModelId) is { } routed
            ? routed
            : settings.Models.FirstOrDefault(model => model.IsDefault) ?? settings.Models.FirstOrDefault();

    /// <summary>One of the saved AI models.</summary>
    /// <exception cref="NotFoundException">There is no saved model with that id.</exception>
    public static AiModel AiModel(AiSettings settings, Guid id) =>
        settings.Models.FirstOrDefault(model => model.Id == id)
            .OrNotFound("That AI model isn't set up any more. Reload the page and choose another.");
}
