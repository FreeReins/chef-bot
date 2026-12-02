using Microsoft.Extensions.DependencyInjection;

namespace ChefBot.Engines;

/// <summary>Wires up the shared engines. <see cref="MealRequirements"/>, <see cref="AiModels"/> and <see cref="PantryFreshness"/> are static.</summary>
public static class EnginesRegistration
{
    public static IServiceCollection AddEngines(this IServiceCollection services)
    {
        // Reads through the accessors, so it lives per request.
        services.AddScoped<ValidationEngine>();
        return services;
    }
}
