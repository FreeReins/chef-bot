using Microsoft.Extensions.DependencyInjection;

namespace ChefBot.Engines;

/// <summary>Wires up the shared engines. <see cref="MealRequirements"/> is the shopping and reminder engines' shared calculation, not an engine.</summary>
public static class EnginesRegistration
{
    public static IServiceCollection AddEngines(this IServiceCollection services)
    {
        services.AddSingleton<AiModelEngine>();
        // Reads through the accessors, so it lives per request.
        services.AddScoped<ValidationEngine>();
        return services;
    }
}
