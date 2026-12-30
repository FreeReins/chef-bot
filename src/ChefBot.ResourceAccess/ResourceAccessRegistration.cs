using System.Net.Sockets;
using ChefBot.ResourceAccess.Contracts.Services;
using ChefBot.ResourceAccess.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace ChefBot.ResourceAccess;

/// <summary>
/// Wires up the resource accessors behind <see cref="Contracts.Services"/>: the PostgreSQL database, the webhook,
/// recipe pages and photos on the web, AI models, ChefBot's releases on GitHub, the backup folder, and the sample
/// recipe, known store and starter plan style files.
/// </summary>
public static class ResourceAccessRegistration
{
    /// <summary>
    /// How ChefBot introduces itself to recipe sites. Some sites turn away requests that don't look like a browser,
    /// so it starts the way browsers do and then says what it is.
    /// </summary>
    private const string WebPageUserAgent = "Mozilla/5.0 (compatible; ChefBot/1.0; self-hosted recipe import)";

    /// <summary>How long startup waits for PostgreSQL to accept connections before giving up.</summary>
    private static readonly TimeSpan DatabaseStartupWait = TimeSpan.FromSeconds(60);

    public static IServiceCollection AddResourceAccess(this IServiceCollection services, ResourceAccessOptions options)
    {
        services.AddDbContext<ChefBotDbContext>(database => database.UseNpgsql(options.ConnectionString));
        services.AddScoped<IRecipeAccess, RecipeAccess>();
        services.AddScoped<IPlanAccess, PlanAccess>();
        services.AddScoped<IPantryAccess, PantryAccess>();
        services.AddScoped<IShoppingListAccess, ShoppingListAccess>();
        services.AddScoped<IAccountAccess, AccountAccess>();
        services.AddScoped<IInboxAccess, InboxAccess>();
        services.AddDataProtection();
        services.AddSingleton<SecretBox>();
        services.AddScoped<ISecuritySettingsAccess, SecuritySettingsAccess>();
        services.AddScoped<INotificationSettingsAccess, NotificationSettingsAccess>();
        services.AddScoped<IBackupSettingsAccess, BackupSettingsAccess>();
        services.AddScoped<IAiSettingsAccess, AiSettingsAccess>();
        services.AddScoped<IAdvancedSettingsAccess, AdvancedSettingsAccess>();
        services.AddScoped<IPlannerSettingsAccess, PlannerSettingsAccess>();
        services.AddScoped<IFeatureSettingsAccess, FeatureSettingsAccess>();
        services.AddScoped<IPlanStyleAccess, PlanStyleAccess>();
        services.AddScoped<IShoppingSettingsAccess, ShoppingSettingsAccess>();
        services.AddScoped<IMessageAccess, MessageAccess>();
        services.AddScoped<IHistoryAccess, HistoryAccess>();
        services.AddScoped<IAchievementAccess, AchievementAccess>();
        services.AddScoped<IFavouriteAccess, FavouriteAccess>();
        services.AddScoped<IReviewAccess, ReviewAccess>();
        services.AddScoped<IRecipeSuggestionAccess, RecipeSuggestionAccess>();
        services.AddScoped<ICookbookAccess, CookbookAccess>();
        services.AddScoped<IRecipeFeedAccess, RecipeFeedAccess>();
        services.AddScoped<IBackupAccess>(provider => new BackupAccess(provider.GetRequiredService<ChefBotDbContext>(), options.BackupFolder));
        services.AddSingleton<ISampleRecipeAccess>(new SampleRecipeAccess(options.SampleRecipesFile));
        services.AddSingleton<IKnownStoreAccess>(new KnownStoreAccess(options.KnownStoresFile));
        services.AddSingleton<IKnownPlanStyleAccess>(new KnownPlanStyleAccess(options.PlanStylesFile));
        services.AddSingleton<IUpdaterAccess>(new WindowsUpdaterAccess(options.UpdaterFolder));
        services.AddHttpClient<INotificationAccess, NotificationAccess>(client => client.Timeout = TimeSpan.FromSeconds(10));
        // To-do apps are set up by an admin and are often on the home network (Home Assistant), so private addresses are allowed.
        services.AddHttpClient<IToDoListAccess, ToDoListAccess>(client => client.Timeout = TimeSpan.FromSeconds(10));
        // AI models are set up by an admin and may run on the home network (Ollama, LM Studio), so private addresses
        // are allowed. Reading a photo or a long recipe can take a minute or more.
        services.AddHttpClient<IAiAccess, AiAccess>(client => client.Timeout = TimeSpan.FromSeconds(180));
        // Photos and recipe pages come from addresses people or web pages choose, so they only reach the public internet.
        services.AddHttpClient<IImageSourceAccess, ImageSourceAccess>(client => client.Timeout = TimeSpan.FromSeconds(20))
            .OnlyToPublicWeb();
        services.AddHttpClient<IWebPageAccess, WebPageAccess>(client =>
            {
                client.Timeout = TimeSpan.FromSeconds(15);
                client.DefaultRequestHeaders.UserAgent.ParseAdd(WebPageUserAgent);
            })
            .OnlyToPublicWeb();
        // Only ever asks GitHub, at a fixed address. GitHub turns away requests without a User-Agent.
        services.AddHttpClient<IReleaseAccess, ReleaseAccess>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(10);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("ChefBot (self-hosted; update check)");
        });

        return services;
    }

    /// <summary>
    /// Creates ChefBot's tables on first start and applies any newer migrations on later ones
    /// (<see cref="DatabaseUpgrade"/>). Waits for PostgreSQL to accept connections first, so ChefBot can start at the
    /// same time as its database. Other errors, such as a wrong password, fail straight away.
    /// </summary>
    public static async Task InitializeDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("ChefBot.Database");
        var giveUpAt = DateTimeOffset.UtcNow + DatabaseStartupWait;

        while (true)
        {
            await using var scope = services.CreateAsyncScope();
            var context = scope.ServiceProvider.GetRequiredService<ChefBotDbContext>();
            var database = context.Database;
            try
            {
                await DatabaseUpgrade.RunAsync(context, logger, cancellationToken);
                return;
            }
            catch (Exception exception) when (IsUnreachable(exception))
            {
                var server = DescribeServer(database.GetConnectionString());
                if (DateTimeOffset.UtcNow >= giveUpAt)
                {
                    throw new InvalidOperationException(
                        $"PostgreSQL at {server} didn't accept connections within {DatabaseStartupWait.TotalSeconds:0} seconds. " +
                        "Check that the database is running and that ConnectionStrings:ChefBot points at it.", exception);
                }

                logger.LogWarning("Waiting for PostgreSQL at {Server}: {Reason}", server, exception.GetBaseException().Message);
                await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);
            }
        }
    }

    /// <summary>True when the database can't be reached yet, as opposed to rejecting what was sent.</summary>
    private static bool IsUnreachable(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is SocketException or NpgsqlException { IsTransient: true })
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Host and port from a connection string, for messages. Never includes the password.</summary>
    private static string DescribeServer(string? connectionString)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        return $"{builder.Host}:{builder.Port}";
    }
}
