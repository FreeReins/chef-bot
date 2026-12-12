using System.Text.RegularExpressions;
using ChefBot.Contracts;
using ChefBot.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;
using ChefBot.Utilities;

namespace ChefBot.Operations.Engines;

/// <summary>
/// Checks on inbox notes, backups, the webhook, the advanced settings and the AI models.
/// </summary>
internal sealed class OperationsValidationEngine(IAccountAccess accounts, IBackupAccess backups)
{
    public const int InboxNoteLength = 500;

    private const int MaxAiModels = 10;

    private const int MaxAiModelName = 60;

    private static readonly Regex ValidBackupName = new(@"^chefbot-backup-\d{8}-\d{6}\.json\.gz$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public async Task<UserAccount> UserAsync(Guid id, CancellationToken cancellationToken) =>
        (await accounts.FindUserAsync(id, cancellationToken)).OrNotFound("That account no longer exists.");

    /// <summary>A short question that only checks a model is reachable and answers in JSON.</summary>
    public AiQuestion ConnectionCheck() => new(
        "You are checking that a connection works. Answer only with the JSON asked for.",
        "Set ok to true.",
        [],
        """{"type":"object","properties":{"ok":{"type":"boolean"}},"required":["ok"],"additionalProperties":false}""",
        "connection_check");

    /// <summary>A trimmed inbox note: not blank, and at most <see cref="InboxNoteLength"/> characters.</summary>
    public string InboxNote(string? text)
    {
        var trimmed = (text ?? string.Empty).Trim();
        Rule.Require(trimmed.Length != 0, "An inbox message needs some text.");

        Rule.Require(trimmed.Length <= InboxNoteLength, $"An inbox message can have at most {InboxNoteLength} characters.");
        return trimmed;
    }

    /// <summary>
    /// The name an uploaded backup is kept under, from when it was made, once it is known to hold accounts (restoring
    /// one without would leave nobody able to sign in) and not to be a backup already in the list.
    /// </summary>
    public string ImportedBackupName(ReceivedBackup received, string name)
    {
        Rule.Require(
            received.Users != 0,
            "That backup has no accounts, so nobody could sign in after restoring it. Choose a backup downloaded from ChefBot's Settings, Backups.");

        Rule.NoConflict(
            backups.List().Any(file => file.Name == name),
            "That backup is already in the list. Open it there to see what it holds or restore it.");
        return name;
    }

    /// <summary>A backup's name, once it is known to be a real backup file and not an attempt to reach another file.</summary>
    public string ExistingBackup(string name)
    {
        Rule.Found(
            ValidBackupName.IsMatch(name ?? string.Empty) && backups.List().Any(file => file.Name == name),
            "There is no backup with that name.");
        return name!;
    }

    /// <summary>The webhook address to save: empty, or a full http or https address.</summary>
    public string Webhook(string? url)
    {
        var trimmed = url?.Trim() ?? string.Empty;
        Rule.Require(trimmed.Length == 0 || trimmed.IsHttpAddress(), "The webhook must be a full http or https address.");
        return trimmed;
    }

    public void BackupLimits(int keepCount, int keepDays)
    {
        Rule.Require(
            keepCount is not (< 0 or > 1000) && keepDays is not (< 0 or > 3650),
            "Keep between 0 and 1000 backups, for between 0 and 3650 days. Zero means no limit.");
    }

    /// <summary>The advanced settings to save, with anything left out set back to its default.</summary>
    public AdvancedSettings Advanced(AdvancedSettingsRequest request)
    {
        var defaults = new AdvancedSettings();
        Rule.Require(
            request.AvoidRepeatDays is not (< 0 or > 365),
            "Recipes can be kept from repeating for between 0 and 365 days. Zero allows repeats.");

        Rule.Require(
            request.ExpiringSoonDays is not (< 0 or > 30),
            "Expiring food can be planned first from between 0 and 30 days before it expires.");

        Rule.Require(
            request.PerishableWithinDays is not (< 1 or > 365),
            "Ingredients worth sharing between meals must keep for between 1 and 365 days.");

        var words = request.Words;
        return new AdvancedSettings
        {
            AvoidRepeatDays = request.AvoidRepeatDays ?? defaults.AvoidRepeatDays,
            ExpiringSoonDays = request.ExpiringSoonDays ?? defaults.ExpiringSoonDays,
            PerishableWithinDays = request.PerishableWithinDays ?? defaults.PerishableWithinDays,
            Words = new ClassifierWords
            {
                BreakfastWords = CourseWordList(words?.Breakfast, defaults.Words.BreakfastWords, "breakfast"),
                SnackWords = CourseWordList(words?.Snack, defaults.Words.SnackWords, "snack"),
                SweetWords = CourseWordList(words?.Sweet, defaults.Words.SweetWords, "sweet"),
                DrinkWords = CourseWordList(words?.Drink, defaults.Words.DrinkWords, "drink"),
                SlowCookerWords = CourseWordList(words?.SlowCooker, defaults.Words.SlowCookerWords, "slow cooker"),
                NotAMealWords = CourseWordList(words?.NotAMeal, defaults.Words.NotAMealWords, "not a meal"),
                MainWords = CourseWordList(words?.Main, defaults.Words.MainWords, "main"),
            },
        };
    }

    /// <summary>One course's words, trimmed, in lower case and without repeats; the default when not given.</summary>
    private static List<string> CourseWordList(IReadOnlyList<string>? words, List<string> fallback, string course)
    {
        if (words is null)
        {
            return fallback;
        }

        var cleaned = words
            .Select(word => word?.Trim().ToLowerInvariant() ?? string.Empty)
            .Where(word => word.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        Rule.Require(
            cleaned.Count <= 100 && !cleaned.Any(word => word.Length > 50),
            $"Keep the {course} words to 100 or fewer, each under 50 letters.");

        return cleaned;
    }

    /// <summary>
    /// Checks the AI models to save: each has its own name and a model id, an OpenAI-compatible one has an address, an
    /// Anthropic one has an API key (a new one, or one already saved for it in <paramref name="current"/>), one of them
    /// is the default, and every task names one of them.
    /// </summary>
    /// <exception cref="RuleViolationException">Something is missing or doesn't match.</exception>
    public AiSettingsRequest Ai(AiSettingsRequest request, AiSettings current)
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
                model.Provider != AiProvider.OpenAiCompatible || endpoint.IsHttpAddress(),
                $"Enter the address {name} is reached at, ending in /v1, such as http://ollama.local:11434/v1.");

            Rule.Require(
                model.Provider != AiProvider.Anthropic || endpoint.Length == 0 || endpoint.IsHttpAddress(),
                $"The address for {name} must be a full http or https address, or empty to use Anthropic's own.");

            bool hasKey;
            if (model.ApiKey is { } key)
            {
                hasKey = key.Trim().Length > 0;
            }
            else
            {
                hasKey = current.Models.Any(saved => saved.Id == model.Id && saved.ApiKey.Length > 0);
            }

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
                $"There is no AI model called {chosen} for {choice.Task.Label()}. Choose one of the models above.");
        }

        return request;
    }

    /// <summary>One of the saved AI models.</summary>
    /// <exception cref="NotFoundException">There is no saved model with that id.</exception>
    public AiModel AiModel(AiSettings settings, Guid id) =>
        settings.Models.FirstOrDefault(model => model.Id == id)
            .OrNotFound("That AI model isn't set up any more. Reload the page and choose another.");
}
