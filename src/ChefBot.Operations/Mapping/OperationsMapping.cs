using ChefBot.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.Utilities;

namespace ChefBot.Operations.Mapping;

/// <summary>
/// Turns the advanced, notification and AI settings, backups and webhook deliveries into responses, and AI
/// settings requests into what is saved.
/// </summary>
internal static class OperationsMapping
{
    public static AdvancedSettingsResponse ToResponse(this AdvancedSettings settings) =>
        new(settings.ToValues(), new AdvancedSettings().ToValues(), settings.IsSaved);

    private static AdvancedSettingsValues ToValues(this AdvancedSettings settings) => new(
        settings.AvoidRepeatDays,
        settings.ExpiringSoonDays,
        settings.PerishableWithinDays,
        new CourseWords(
            [.. settings.Words.BreakfastWords],
            [.. settings.Words.SnackWords],
            [.. settings.Words.SweetWords],
            [.. settings.Words.DrinkWords],
            [.. settings.Words.SlowCookerWords],
            [.. settings.Words.NotAMealWords],
            [.. settings.Words.MainWords]));

    public static FeaturesResponse ToResponse(this FeatureSettings settings) => new(
        settings.FoodWasteTips,
        settings.CalendarFeed,
        settings.RecipeFeeds,
        settings.ReviewAfterCooking,
        settings.Cookbooks,
        settings.RecipeHealth,
        settings.Achievements,
        settings.AiTools,
        settings.ToDoApps,
        settings.Notifications);

    public static NotificationSettingsResponse ToResponse(this NotificationSettings settings) => new(
        settings.WebhookUrl,
        settings.PlanReady,
        settings.SlowCooker,
        settings.MealsToday,
        settings.ExpiringFood,
        settings.Shopping,
        settings.DailyTime,
        settings.LastDailyRunOn,
        settings.Achievements);

    /// <summary>The settings to save from a checked request. API keys left out keep the saved ones.</summary>
    public static AiSettings ToAiSettings(this AiSettingsRequest request, AiSettings current)
    {
        var defaultName = request.DefaultModel?.Trim() ?? string.Empty;
        var models = request.Models.Select((draft, index) =>
        {
            var saved = current.Models.FirstOrDefault(model => model.Id == draft.Id);
            return new AiModel
            {
                Id = saved?.Id ?? Guid.CreateVersion7(),
                Name = draft.Name.Trim(),
                Provider = draft.Provider,
                Model = draft.Model.Trim(),
                Endpoint = draft.Endpoint?.Trim() ?? string.Empty,
                ApiKey = draft.ApiKey?.Trim() ?? saved?.ApiKey ?? string.Empty,
                IsDefault = string.Equals(draft.Name.Trim(), defaultName, StringComparison.OrdinalIgnoreCase),
                Position = index,
            };
        }).ToList();

        var routes = (request.Tasks ?? [])
            .Where(choice => !string.IsNullOrWhiteSpace(choice.Model))
            .Select(choice => (choice.Task, Model: models.First(model => string.Equals(model.Name, choice.Model!.Trim(), StringComparison.OrdinalIgnoreCase))))
            .Where(choice => !choice.Model.IsDefault)
            .DistinctBy(choice => choice.Task)
            .Select(choice => new AiRoute { Task = choice.Task, ModelId = choice.Model.Id })
            .ToList();
        return new AiSettings { Models = models, Routes = routes };
    }

    public static AiSettingsResponse ToResponse(this AiSettings settings) => new(
        settings.Models.Select(model => model.ToResponse()).ToList(),
        settings.Models.FirstOrDefault(model => model.IsDefault)?.Name,
        Enum.GetValues<AiTask>().Select(task => new AiTaskResponse(
            task,
            task.Label(),
            task.Description(),
            RoutedModelName(settings, task))).ToList());

    /// <summary>The name of the model a task is routed to; null when it isn't routed.</summary>
    private static string? RoutedModelName(AiSettings settings, AiTask task)
    {
        if (settings.Routes.FirstOrDefault(route => route.Task == task) is not { } route)
        {
            return null;
        }

        return settings.Models.FirstOrDefault(model => model.Id == route.ModelId)?.Name;
    }

    public static AiModelResponse ToResponse(this AiModel model) =>
        new(model.Id, model.Name, model.Provider, model.Model, model.Endpoint, model.ApiKey.Length > 0);

    public static UpdateInstallResponse ToResponse(this UpdateInstall install) => new(install.State, install.Version, install.Message, install.At);

    public static BackupFile ToResponse(this StoredBackup file) => new(file.Name, file.CreatedAt, file.SizeBytes);

    public static BackupSummary ToResponse(this BackupCounts counts) => new(
        counts.Recipes, counts.RecipePhotos, counts.MealPlans, counts.PlannedMeals,
        counts.ShoppingItems, counts.PantryItems, counts.ManualShoppingItems, counts.Users, counts.GroceryStores, counts.PlanStyles);

    public static DeliveryResult ToResponse(this Delivery delivery) => new(delivery.Delivered, delivery.Problem);
}
