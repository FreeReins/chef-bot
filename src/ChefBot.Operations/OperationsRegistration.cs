using ChefBot.Contracts.Services;
using ChefBot.Operations.Engines;
using ChefBot.Operations.Managers;
using Microsoft.Extensions.DependencyInjection;

namespace ChefBot.Operations;

/// <summary>Wires up <see cref="INotificationManager"/>, <see cref="IMaintenanceManager"/> and the engines behind them.</summary>
public static class OperationsRegistration
{
    public static IServiceCollection AddOperations(this IServiceCollection services)
    {
        services.AddSingleton<NotificationEngine>();
        services.AddSingleton<ReleaseEngine>();
        // Reads through the accessors, so it lives per request.
        services.AddScoped<OperationsValidationEngine>();

        // One per request or message, sharing one database transaction.
        services.AddScoped<INotificationManager, NotificationManager>();
        services.AddScoped<IMaintenanceManager, MaintenanceManager>();
        return services;
    }
}
