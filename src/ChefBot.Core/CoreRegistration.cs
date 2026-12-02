using ChefBot.Contracts;
using ChefBot.Contracts.Services;
using ChefBot.Core.Accounts.Engines;
using ChefBot.Core.Managers;
using ChefBot.Core.Operations.Engines;
using ChefBot.Core.Planning.Engines;
using ChefBot.Core.Recipes.Engines;
using ChefBot.Core.Recipes.Engines.Contracts;
using ChefBot.Core.Recipes.Engines.Transformation;
using ChefBot.Engines;
using ChefBot.ResourceAccess;
using ChefBot.Utilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Wolverine;
using Wolverine.EntityFrameworkCore;
using Wolverine.ErrorHandling;
using Wolverine.Postgresql;

namespace ChefBot.Core;

/// <summary>
/// Wires up everything behind the manager interfaces in <see cref="Contracts.Services"/>: managers, engines,
/// resource accessors and utilities, the PostgreSQL database and the message bus's storage in it.
/// </summary>
public static class CoreRegistration
{
    /// <summary>The schema that holds the message bus's own tables, next to ChefBot's.</summary>
    public const string MessagingSchema = "wolverine";

    public static IServiceCollection AddChefBotCore(this IServiceCollection services, IConfiguration configuration)
    {
        var planner = configuration.GetSection("Planner").Get<PlannerOptions>() ?? new PlannerOptions();
        planner.Validate();

        // Settings and reference data: loaded once, never changed while running.
        services.AddSingleton(planner);
        services.AddSingleton(IngredientCatalog.FromJson(File.ReadAllText(DataPath(configuration, "Data:IngredientCatalog", "config/ingredients.json"))));
        services.AddUtilities();

        // Resource access: PostgreSQL, the webhook, recipe pages and photos on the web, AI models, the backup folder, and the sample recipe, known store and starter plan style files.
        services.AddResourceAccess(new ResourceAccessOptions(
            ConnectionString(configuration),
            StoragePath(configuration, "Data:Backups", "backups"),
            DataPath(configuration, "Data:SampleRecipes", "config/sample-recipes.json"),
            DataPath(configuration, "Data:KnownStores", "config/stores.json"),
            DataPath(configuration, "Data:PlanStyles", "config/plan-styles.json")));

        // Engines. They hold no state; the validation engines read through the accessors, so they live per request.
        services.AddEngines();
        // Recipe file formats, chosen by file name ending and then by the first one that recognises the file.
        // Add a line here for each new kind of file; put specific formats before general ones like JsonRecipeFormat.
        services.AddSingleton<IRecipeFileFormat, MealieBackupFormat>();
        services.AddSingleton<IRecipeFileFormat, JsonRecipeFormat>();
        // Recipe page readers, chosen by the first that handles the page's address. Add a line here for each site
        // reader in Recipes/Engines/Transformation/Sites/, before SchemaOrgPage, which reads any site.
        services.AddSingleton<SchemaRecipe>();
        services.AddSingleton<IRecipePageReader, SchemaOrgPage>();
        services.AddSingleton<TransformationEngine>();
        services.AddSingleton<IngredientEngine>();
        services.AddSingleton<PlanningEngine>();
        services.AddSingleton<ShoppingEngine>();
        services.AddSingleton<SuggestionEngine>();
        services.AddSingleton<SecurityEngine>();
        services.AddSingleton<NotificationEngine>();
        services.AddSingleton<CalendarEngine>();
        services.AddSingleton<HistoryEngine>();
        services.AddSingleton<AchievementEngine>();
        services.AddScoped<AccountValidationEngine>();
        services.AddScoped<OperationsValidationEngine>();
        services.AddScoped<PlanValidationEngine>();
        services.AddScoped<ShoppingValidationEngine>();
        services.AddScoped<RecipeValidationEngine>();

        // Managers: one per request or message, sharing one database transaction.
        services.AddScoped<IPlanManager, PlanManager>();
        services.AddScoped<IPantryManager, PantryManager>();
        services.AddScoped<IRecipeManager, RecipeManager>();
        services.AddScoped<IAccountManager, AccountManager>();
        services.AddScoped<IMaintenanceManager, MaintenanceManager>();

        return services;
    }

    /// <summary>
    /// Keeps the message bus's messages in PostgreSQL, in the <see cref="MessagingSchema"/> schema, so commands and
    /// events published by the managers are saved in the same transaction as their data and survive a restart.
    /// Their JSON comes from <see cref="ContractJsonContext"/>, made at build time.
    /// </summary>
    public static void UseChefBotMessageStorage(this WolverineOptions wolverine, IConfiguration configuration)
    {
        wolverine.UseSystemTextJsonForSerialization(json => json.TypeInfoResolverChain.Insert(0, ContractJsonContext.Default));
        wolverine.PersistMessagesWithPostgresql(ConnectionString(configuration), MessagingSchema);
        wolverine.UseEntityFrameworkCoreTransactions();
        wolverine.Policies.UseDurableLocalQueues();
        wolverine.UseChefBotQueues();
        wolverine.UseChefBotErrorPolicies();
    }

    /// <summary>
    /// Each handler of an event runs on its own (it can fail, retry or wait without holding up the others), on the
    /// queue named by its <c>[StickyHandler]</c>. Queue routing stays in this one method, so a queue can later move
    /// to another transport without touching the handlers.
    /// </summary>
    private static void UseChefBotQueues(this WolverineOptions wolverine)
    {
        wolverine.MultipleHandlerBehavior = MultipleHandlerBehavior.Separated;
        wolverine.Durability.MessageIdentity = MessageIdentity.IdAndDestination;

        wolverine.LocalQueue(MessageQueues.Plans).UseDurableInbox().Sequential();
        wolverine.LocalQueue(MessageQueues.History).UseDurableInbox().Sequential();
        wolverine.LocalQueue(MessageQueues.Achievements).UseDurableInbox().Sequential();
        wolverine.LocalQueue(MessageQueues.Maintenance).UseDurableInbox().Sequential();
        wolverine.LocalQueue(MessageQueues.Ai).UseDurableInbox().Sequential();
        wolverine.LocalQueue(MessageQueues.Images).UseDurableInbox().MaximumParallelMessages(2);
        wolverine.LocalQueue(MessageQueues.Notifications).UseDurableInbox().MaximumParallelMessages(2);
        wolverine.LocalQueue(MessageQueues.Inbox).UseDurableInbox().Sequential();
        wolverine.LocalQueue(MessageQueues.Live).BufferedInMemory();
    }

    /// <summary>
    /// Retries come from here, never from handlers. A database that hiccups is retried at once, then later; an
    /// outside service that is down is retried over the next half hour; anything else is a bug, and goes straight to
    /// the dead-letter table (wolverine_dead_letters), where it can be replayed once fixed.
    /// </summary>
    private static void UseChefBotErrorPolicies(this WolverineOptions wolverine)
    {
        wolverine.Policies.OnException<NpgsqlException>(exception => exception.IsTransient)
            .Or<TimeoutException>()
            .Or<DbUpdateException>(exception => exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            .RetryWithCooldown(TimeSpan.FromMilliseconds(50), TimeSpan.FromMilliseconds(250), TimeSpan.FromSeconds(1))
            .Then.ScheduleRetry(TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(30))
            .Then.MoveToErrorQueue();

        wolverine.Policies.OnException<HttpRequestException>()
            .Or<TaskCanceledException>()
            .Or<TransientDeliveryException>()
            .Or<AiUnavailableException>(exception => exception.IsTransient)
            .ScheduleRetry(TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(30))
            .Then.MoveToErrorQueue();

        wolverine.Policies.OnAnyException().MoveToErrorQueue();
    }

    /// <summary>
    /// Creates ChefBot's tables on first start and applies any newer migrations on later ones
    /// (ResourceAccessRegistration.InitializeDatabaseAsync). Waits for PostgreSQL to accept connections first, so ChefBot can start at the
    /// same time as its database. Other errors, such as a wrong password, fail straight away. Run it before the
    /// message bus starts, so no handler meets an old schema.
    /// </summary>
    public static Task InitializeChefBotDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default) =>
        services.InitializeDatabaseAsync(cancellationToken);

    /// <summary>
    /// Resolves a path to a file ChefBot ships with, such as the ingredient catalog, from settings. Relative paths are
    /// relative to the application folder.
    /// </summary>
    public static string DataPath(IConfiguration configuration, string key, string fallback) =>
        Resolve(AppContext.BaseDirectory, configuration[key] is { Length: > 0 } configured ? configured : fallback);

    /// <summary>
    /// The folder that holds everything ChefBot writes and must keep: its database, session keys, HTTPS certificate,
    /// backups and settings.json (Data:Root). A relative path is relative to the application folder, which is also the
    /// default; the container image sets /data.
    /// </summary>
    public static string DataRoot(IConfiguration configuration) => DataPath(configuration, "Data:Root", ".");

    /// <summary>Resolves a path to something ChefBot writes, from settings. Relative paths are relative to <see cref="DataRoot"/>.</summary>
    public static string StoragePath(IConfiguration configuration, string key, string fallback) =>
        Resolve(DataRoot(configuration), configuration[key] is { Length: > 0 } configured ? configured : fallback);

    private static string Resolve(string folder, string path) =>
        Path.GetFullPath(Path.IsPathRooted(path) ? path : Path.Combine(folder, path));

    private static string ConnectionString(IConfiguration configuration) =>
        configuration.GetConnectionString("ChefBot")
        ?? throw new InvalidOperationException("Set the ConnectionStrings__ChefBot setting to a PostgreSQL connection string.");
}
