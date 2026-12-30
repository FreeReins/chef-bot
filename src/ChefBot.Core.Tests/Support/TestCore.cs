using ChefBot.Accounts.Engines;
using ChefBot.Accounts.Managers;
using ChefBot.Contracts;
using ChefBot.Contracts.Messages;
using ChefBot.Planning.Managers;
using ChefBot.Planning.Engines;
using ChefBot.Recipes.Engines;
using ChefBot.Recipes.Engines.Transformation;
using ChefBot.Recipes.Managers;
using ChefBot.Operations.Engines;
using ChefBot.Operations.Managers;
using ChefBot.ResourceAccess.Contracts.Services;
using ChefBot.Utilities;
using Microsoft.Extensions.DependencyInjection;

namespace ChefBot.Core.Tests.Support;

/// <summary>
/// Managers built on the fakes above, with the real engines. They are made by dependency injection, so a manager
/// that takes a new accessor or engine needs only that registered here, not a change to every call.
/// </summary>
internal sealed class TestCore
{
    private readonly Lazy<ServiceProvider> services;

    public TestCore(PlannerOptions? options = null)
    {
        Plans = new FakePlans(Recipes);
        Favourites = new FakeFavourites(Accounts);
        Recipes.Favourites = () => Favourites.Rows;
        Recipes.Suggestions = () => Suggestions.Rows;
        Options = options ?? TestData.Options;
        services = new(Register);
    }

    public FixedClock Clock { get; } = new();

    public FakeRecipes Recipes { get; } = new();

    public FakePlans Plans { get; }

    public FakePantry Pantry { get; } = new();

    public FakeShoppingList ShoppingList { get; } = new();

    public FakeAccounts Accounts { get; } = new();

    public FakeHistory History { get; } = new();

    public FakeInbox Inbox { get; } = new();

    public FakeAchievements Achievements { get; } = new();

    public FakeWebhook Webhook { get; } = new();

    private int handled;

    public FakeFavourites Favourites { get; }

    public FakeReviews Reviews { get; } = new();

    public FakeSettings Settings { get; } = new();

    public FakeBackups Backups => field ??= new(Clock);

    public FakeImageSource Images { get; } = new();

    public FakeWebPages Web { get; } = new();

    public FakeReleases Releases { get; } = new();

    public FakeUpdater Updater { get; } = new();

    public FakeToDoLists ToDoLists { get; } = new();

    public FakeAi Ai { get; } = new();

    public FakeRecipeSuggestions Suggestions { get; } = new();

    public FakeCookbooks Cookbooks { get; } = new();

    public FakeRecipeFeeds RecipeFeeds { get; } = new();

    public FakeMessages Messages { get; } = new();

    public FakeKnownStores KnownStores { get; } = new();

    public FakeKnownPlanStyles KnownStyles { get; } = new();

    public PlannerOptions Options { get; }

    public PlanManager PlanManager() => Make<PlanManager>();

    public PlanViewManager PlanViewManager() => Make<PlanViewManager>();

    public PlanSettingsManager PlanSettingsManager() => Make<PlanSettingsManager>();

    public ShoppingManager ShoppingManager() => Make<ShoppingManager>();

    public PantryManager PantryManager() => Make<PantryManager>();

    public RecipeManager RecipeManager() => Make<RecipeManager>();

    public RecipeImportManager RecipeImportManager() => Make<RecipeImportManager>();

    public RecipeSuggestionManager RecipeSuggestionManager() => Make<RecipeSuggestionManager>();

    public JournalManager JournalManager() => Make<JournalManager>();

    public RecipeFeedManager RecipeFeedManager() => Make<RecipeFeedManager>();

    public AccountManager AccountManager() => Make<AccountManager>();

    public MaintenanceManager MaintenanceManager() => Make<MaintenanceManager>();

    public NotificationManager NotificationManager() => Make<NotificationManager>();

    /// <summary>
    /// Does what the background handlers do in the app with the events published since the last call: writes the
    /// food history, brings the open plans in line after a pantry, store or settings change, a plan's shopping list
    /// in line after a recipe is added to it, the week the schedule is due for, and the plan styles in line after a cookbook is removed.
    /// </summary>
    public async Task HandleEventsAsync()
    {
        while (handled < Messages.Published.Count)
        {
            switch (Messages.Published[handled++])
            {
                case IKitchenMoment moment:
                    await JournalManager().RecordHistoryAsync(moment, Guid.NewGuid(), default);
                    break;
                case PantryChanged or GroceryStoresChanged or PlanningSettingsChanged:
                    await PlanManager().RefreshOpenPlansAsync(default);
                    break;
                case MealAdded added:
                    await PlanManager().CatchUpAsync(added.PlanId, default);
                    break;
                case ScheduledWeekDue due:
                    await PlanManager().StageScheduledWeekAsync(due.WeekStart, default);
                    break;
                case CookbookRemoved removed:
                    await PlanSettingsManager().ForgetCookbookAsync(removed.CookbookId, default);
                    break;
            }
        }
    }

    /// <summary>A new manager or validation engine each call, as each request gets in the app; the fakes and other engines are shared.</summary>
    public T Make<T>()
        where T : notnull => services.Value.GetRequiredService<T>();

    private ServiceProvider Register()
    {
        var services = new ServiceCollection();

        // Fakes for every accessor.
        services.AddSingleton<IRecipeAccess>(Recipes);
        services.AddSingleton<IPlanAccess>(Plans);
        services.AddSingleton<IPantryAccess>(Pantry);
        services.AddSingleton<IShoppingListAccess>(ShoppingList);
        services.AddSingleton<IAccountAccess>(Accounts);
        services.AddSingleton<IHistoryAccess>(History);
        services.AddSingleton<IInboxAccess>(Inbox);
        services.AddSingleton<IAchievementAccess>(Achievements);
        services.AddSingleton<INotificationAccess>(Webhook);
        services.AddSingleton<IFavouriteAccess>(Favourites);
        services.AddSingleton<IReviewAccess>(Reviews);
        services.AddSingleton<ISecuritySettingsAccess>(Settings);
        services.AddSingleton<INotificationSettingsAccess>(Settings);
        services.AddSingleton<IBackupSettingsAccess>(Settings);
        services.AddSingleton<IAiSettingsAccess>(Settings);
        services.AddSingleton<IAdvancedSettingsAccess>(Settings);
        services.AddSingleton<IPlannerSettingsAccess>(Settings);
        services.AddSingleton<IFeatureSettingsAccess>(Settings);
        services.AddSingleton<IPlanStyleAccess>(Settings);
        services.AddSingleton<IShoppingSettingsAccess>(Settings);
        services.AddSingleton<IImageSourceAccess>(Images);
        services.AddSingleton<IWebPageAccess>(Web);
        services.AddSingleton<IReleaseAccess>(Releases);
        services.AddSingleton<IUpdaterAccess>(Updater);
        services.AddSingleton<IToDoListAccess>(ToDoLists);
        services.AddSingleton<IAiAccess>(Ai);
        services.AddSingleton<IRecipeSuggestionAccess>(Suggestions);
        services.AddSingleton<ICookbookAccess>(Cookbooks);
        services.AddSingleton<IRecipeFeedAccess>(RecipeFeeds);
        services.AddSingleton<IMessageAccess>(Messages);
        services.AddSingleton<IKnownStoreAccess>(KnownStores);
        services.AddSingleton<IKnownPlanStyleAccess>(KnownStyles);
        services.AddSingleton<ISampleRecipeAccess>(new NoSamples());
        services.AddSingleton<IBackupAccess>(Backups);

        // Settings, utilities and the real engines.
        services.AddSingleton<TimeProvider>(Clock);
        services.AddSingleton(Options);
        services.AddSingleton(TestData.Catalog);
        services.AddSingleton<IPasswordHasher>(new PlainHasher());
        services.AddTransient<PlanWriteLock>();
        services.AddSingleton(TestData.Transformation);
        services.AddSingleton(TestData.Ingredients);
        services.AddSingleton(TestData.Shopping);
        services.AddSingleton(TestData.Suggestions);
        services.AddSingleton<PlanningEngine>();
        services.AddSingleton(TestData.Calendar);
        services.AddSingleton<ScheduleEngine>();
        services.AddSingleton(TestData.Placement);
        services.AddSingleton<HistoryEngine>();
        services.AddSingleton(TestData.Achievements);
        services.AddSingleton<RecipeHealthEngine>();
        services.AddSingleton<RecipePhotoEngine>();
        services.AddSingleton(new RecipeFeedEngine([new StandardFeed()]));
        services.AddSingleton(TestData.Notifications);
        services.AddSingleton<ReleaseEngine>();
        services.AddSingleton<SecurityEngine>();
        services.AddTransient<AccountValidationEngine>();
        services.AddTransient<OperationsValidationEngine>();
        services.AddTransient<PlanValidationEngine>();
        services.AddTransient<ShoppingValidationEngine>();
        services.AddTransient<RecipeValidationEngine>();
        services.AddTransient<JournalValidationEngine>();

        // The managers under test.
        services.AddTransient<Purchases>();
        services.AddTransient<PlanInputs>();
        services.AddTransient<PlanManager>();
        services.AddTransient<PlanViewManager>();
        services.AddTransient<PlanSettingsManager>();
        services.AddTransient<ShoppingManager>();
        services.AddTransient<PantryManager>();
        services.AddTransient<MaintenanceManager>();
        services.AddTransient<RecipeManager>();
        services.AddTransient<RecipeImportManager>();
        services.AddTransient<RecipeSuggestionManager>();
        services.AddTransient<JournalManager>();
        services.AddTransient<RecipeFeedManager>();
        services.AddTransient<AccountManager>();
        services.AddTransient<NotificationManager>();

        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });
    }
}
