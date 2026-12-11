using ChefBot.Contracts.Services;
using ChefBot.Planning.Engines;
using ChefBot.Planning.Managers;
using ChefBot.Utilities;
using Microsoft.Extensions.DependencyInjection;

namespace ChefBot.Planning;

/// <summary>
/// Wires up <see cref="IPlanManager"/>, <see cref="IPlanViewManager"/>, <see cref="IPlanSettingsManager"/>, <see cref="IShoppingManager"/>,
/// <see cref="IPantryManager"/> and the planning, shopping, suggestion and
/// calendar engines behind them, with the planner's tuning from settings.
/// </summary>
public static class PlanningRegistration
{
    public static IServiceCollection AddPlanning(this IServiceCollection services, PlannerOptions planner)
    {
        // Loaded once from settings, never changed while running.
        services.AddSingleton(planner);

        // They hold no state; the validation engines read through the accessors, so they live per request.
        services.AddSingleton<IngredientEngine>();
        services.AddSingleton<PlanningEngine>();
        services.AddSingleton<ShoppingEngine>();
        services.AddSingleton<SuggestionEngine>();
        services.AddSingleton<CalendarEngine>();
        services.AddSingleton<ScheduleEngine>();
        services.AddSingleton<MealPlacementEngine>();
        services.AddScoped<PlanValidationEngine>();
        services.AddScoped<ShoppingValidationEngine>();

        // One per request or message, sharing one database transaction. Every one that writes plans or the shopping
        // list takes the same PlanWriteLock (a singleton, from AddUtilities).
        services.AddScoped<Purchases>();
        services.AddScoped<PlanInputs>();
        services.AddScoped<IPlanManager, PlanManager>();
        services.AddScoped<IPlanViewManager, PlanViewManager>();
        services.AddScoped<IPlanSettingsManager, PlanSettingsManager>();
        services.AddScoped<IShoppingManager, ShoppingManager>();
        services.AddScoped<IPantryManager, PantryManager>();
        return services;
    }
}
