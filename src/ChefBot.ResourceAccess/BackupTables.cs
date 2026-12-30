using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ChefBot.ResourceAccess.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace ChefBot.ResourceAccess;

/// <summary>The tables a backup holds, and how each is written, read back and cleared.</summary>
internal static class BackupTables
{
    /// <summary>
    /// Every table a backup holds, parents before children. Each one is a property of the backup file's JSON,
    /// under the name given, so names never change. A new table is one line here and its
    /// <c>[JsonSerializable(typeof(List&lt;...&gt;))]</c> on <see cref="BackupJson"/>. Restoring clears the
    /// tables in reverse order, then inserts them in the order the file lists them, which is this one: a table comes
    /// after the tables it points at, so a restore takes one pass over the file. Rows reached through <c>Include</c> are written inside their parent.
    /// </summary>
    public static readonly IReadOnlyList<BackupTable> All =
    [
        new BackupTable<RecipeEntity>("recipes", BackupJson.Default.ListRecipeEntity,
            rows => rows.Include(recipe => recipe.Ingredients).Include(recipe => recipe.Images).AsSplitQuery()),

        // The recipe photos' bytes. Empty in backups made before ChefBot kept photos.
        new BackupTable<RecipeImageDataEntity>("recipeImageData", BackupJson.Default.ListRecipeImageDataEntity),

        new BackupTable<MealPlanEntity>("mealPlans", BackupJson.Default.ListMealPlanEntity,
            rows => rows.Include(plan => plan.Meals).ThenInclude(meal => meal.CustomIngredients).Include(plan => plan.ShoppingItems).AsSplitQuery(),
            prepare: DropMealRecipes),

        new BackupTable<PantryItemEntity>("pantryItems", BackupJson.Default.ListPantryItemEntity),

        // Empty in backups made before things could be added to the shopping list by hand.
        new BackupTable<ManualShoppingItemEntity>("manualShoppingItems", BackupJson.Default.ListManualShoppingItemEntity),

        new BackupTable<UserEntity>("users", BackupJson.Default.ListUserEntity, beforeRestore: EndSessionsAsync),
        new BackupTable<SecuritySettingsEntity>("security", BackupJson.Default.ListSecuritySettingsEntity),
        new BackupTable<NotificationSettingsEntity>("notifications", BackupJson.Default.ListNotificationSettingsEntity),
        new BackupTable<BackupSettingsEntity>("backups", BackupJson.Default.ListBackupSettingsEntity),

        // Empty in backups made before the weekly schedule remembered what it staged.
        new BackupTable<ScheduleStateEntity>("schedule", BackupJson.Default.ListScheduleStateEntity),

        // Empty in backups made before stores could be chosen in the web page.
        new BackupTable<GroceryStoreEntity>("groceryStores", BackupJson.Default.ListGroceryStoreEntity),

        // Empty in backups made before households could keep their own plan styles.
        new BackupTable<PlanStyleEntity>("planStyles", BackupJson.Default.ListPlanStyleEntity),

        // The to-do apps, with their access tokens. Empty in backups made before the shopping list could be sent to one.
        new BackupTable<ShoppingTargetEntity>("shoppingTargets", BackupJson.Default.ListShoppingTargetEntity),

        // The calendar feed's secret. Empty in backups made before the meal plan had a calendar feed.
        new BackupTable<CalendarFeedEntity>("calendarFeed", BackupJson.Default.ListCalendarFeedEntity),

        // The food history. Empty in backups made before ChefBot kept one.
        new BackupTable<FoodMomentEntity>("foodMoments", BackupJson.Default.ListFoodMomentEntity),

        // Who has which recipe as a favourite. Empty in backups made before favourites.
        new BackupTable<RecipeFavouriteEntity>("recipeFavourites", BackupJson.Default.ListRecipeFavouriteEntity),

        // Everyone's ratings and notes on recipes. Empty in backups made before reviews.
        new BackupTable<RecipeReviewEntity>("recipeReviews", BackupJson.Default.ListRecipeReviewEntity),

        // The people plans are for, the weekly schedule and leftovers. Empty in backups made before these were settings.
        new BackupTable<PlannerSettingsEntity>("planner", BackupJson.Default.ListPlannerSettingsEntity),

        // Repeats, expiring food, perishables and the course words. Empty in backups made before these were settings.
        new BackupTable<AdvancedSettingsEntity>("advanced", BackupJson.Default.ListAdvancedSettingsEntity),

        // The calendar feed's meal times. Empty in backups made before these were settings.
        new BackupTable<CalendarSettingsEntity>("calendarTimes", BackupJson.Default.ListCalendarSettingsEntity),

        // The achievement tiers and chef ranks already announced. Empty in backups made before they were kept.
        new BackupTable<AchievementUnlockEntity>("achievementUnlocks", BackupJson.Default.ListAchievementUnlockEntity),

        // The AI models, with their API keys, and the tasks sent to a model other than the default. Empty in backups
        // made before ChefBot could use AI models.
        new BackupTable<AiModelEntity>("aiModels", BackupJson.Default.ListAiModelEntity),
        new BackupTable<AiRouteEntity>("aiRoutes", BackupJson.Default.ListAiRouteEntity),

        // What AI models suggested recipes are missing. Empty in backups made before ChefBot could suggest them.
        new BackupTable<RecipeSuggestionEntity>("recipeSuggestions", BackupJson.Default.ListRecipeSuggestionEntity),

        // The cookbooks; each recipe lists the ones it is in. Empty in backups made before cookbooks.
        new BackupTable<CookbookEntity>("cookbooks", BackupJson.Default.ListCookbookEntity),

        // Each person's inbox, the messages behind the bell. Empty in backups made before the inbox.
        new BackupTable<InboxEntryEntity>("inboxEntries", BackupJson.Default.ListInboxEntryEntity),

        // The recipe feeds read every day. What they staged isn't kept: the next check finds it again. Empty in
        // backups made before recipe feeds.
        new BackupTable<RecipeFeedEntity>("recipeFeeds", BackupJson.Default.ListRecipeFeedEntity),

        // Which optional features are on. Empty in backups made before features could be turned off, which leaves them on.
        new BackupTable<FeatureSettingsEntity>("features", BackupJson.Default.ListFeatureSettingsEntity),
    ];

    /// <summary>
    /// For each table, the other tables it has a foreign key to, its children's included: those whose rows a restore
    /// inserts first.
    /// </summary>
    public static IReadOnlyDictionary<string, IReadOnlySet<string>> Dependencies(IModel model)
    {
        var tableOf = new Dictionary<Type, string>();
        foreach (var table in All)
        {
            var parents = new Queue<Type>([table.EntityType]);
            while (parents.TryDequeue(out var parent))
            {
                tableOf[parent] = table.Name;
                foreach (var child in model.FindEntityType(parent)!.GetNavigations().Where(navigation => navigation.IsCollection))
                {
                    parents.Enqueue(child.TargetEntityType.ClrType);
                }
            }
        }

        var dependencies = All.ToDictionary(table => table.Name, _ => new HashSet<string>());
        foreach (var (type, name) in tableOf)
        {
            foreach (var key in model.FindEntityType(type)!.GetForeignKeys())
            {
                if (tableOf.TryGetValue(key.PrincipalEntityType.ClrType, out var principal) && principal != name)
                {
                    dependencies[name].Add(principal);
                }
            }
        }

        return dependencies.ToDictionary(entry => entry.Key, entry => (IReadOnlySet<string>)entry.Value);
    }

    /// <summary>A planned meal points at its recipe by id; the recipe itself is written once, under recipes.
    /// Older backups wrote each meal's recipe as well.</summary>
    private static void DropMealRecipes(MealPlanEntity plan)
    {
        foreach (var meal in plan.Meals)
        {
            meal.Recipe = null;
        }
    }

    /// <summary>
    /// Everyone signs in again after a restore. Passwords go back to the backup's, and so would the session
    /// versions, which would bring back sessions that a password change since then had ended (a stolen cookie,
    /// say). So each account's version moves past both its current one and the backup's, which no cookie
    /// carries. An account removed since the backup has no current version; its sessions ended when it was
    /// removed, unless its password also changed between the backup and the removal.
    /// </summary>
    private static async Task<Action<UserEntity>> EndSessionsAsync(ChefBotDbContext db, CancellationToken cancellationToken)
    {
        var currentVersions = await db.Users.AsNoTracking().ToDictionaryAsync(user => user.Id, user => user.SessionVersion, cancellationToken);
        return user => user.SessionVersion = Math.Max(user.SessionVersion, currentVersions.GetValueOrDefault(user.Id)) + 1;
    }

    /// <summary>A table of <typeparamref name="TEntity"/> rows.</summary>
    /// <param name="name">The table's property in the backup file's JSON.</param>
    /// <param name="json">How a list of its rows is written, made at build time.</param>
    /// <param name="query">Includes the rows' children, which are written inside them.</param>
    /// <param name="prepare">Tidies a row just read from the database or from a backup file.</param>
    /// <param name="beforeRestore">
    /// Reads what it needs from the current rows, before they are cleared, and gives how to adjust each restored row.
    /// </param>
    private sealed class BackupTable<TEntity>(
        string name,
        JsonTypeInfo<List<TEntity>> json,
        Func<IQueryable<TEntity>, IQueryable<TEntity>>? query = null,
        Action<TEntity>? prepare = null,
        Func<ChefBotDbContext, CancellationToken, Task<Action<TEntity>>>? beforeRestore = null) : BackupTable
        where TEntity : class
    {
        /// <summary>Bytes the writer holds before they go to the file: about one row, however big the table.</summary>
        private const int FlushAt = 64 * 1024;

        /// <summary>Rows inserted together on restore; fewer when they are big, such as photos.</summary>
        private const int BatchRows = 500;

        /// <summary>The most JSON, in bytes, behind the rows inserted together on restore.</summary>
        private const long BatchBytes = 8 * 1024 * 1024;

        private readonly JsonTypeInfo<TEntity> row = (JsonTypeInfo<TEntity>)json.Options.GetTypeInfo(typeof(TEntity));

        public override string Name => name;

        public override Type EntityType => typeof(TEntity);

        public override async Task WriteAsync(ChefBotDbContext db, Utf8JsonWriter writer, CancellationToken cancellationToken)
        {
            // Row by row, flushed as it goes: the photo table alone can be hundreds of MB, and a writer over a stream
            // keeps everything written until it is flushed.
            var rows = db.Set<TEntity>().AsNoTracking();
            writer.WritePropertyName(name);
            writer.WriteStartArray();
            await foreach (var entity in (query?.Invoke(rows) ?? rows).AsAsyncEnumerable().WithCancellation(cancellationToken))
            {
                prepare?.Invoke(entity);
                JsonSerializer.Serialize(writer, entity, row);
                if (writer.BytesPending >= FlushAt)
                {
                    await writer.FlushAsync(cancellationToken);
                }
            }

            writer.WriteEndArray();
        }

        public override async Task<int> CheckAsync(BackupFileReader reader, CancellationToken cancellationToken)
        {
            var count = 0;
            await foreach (var entity in reader.RowsAsync(row, cancellationToken))
            {
                prepare?.Invoke(entity);
                count++;
            }

            return count;
        }

        public override async Task<BackupRows> StartRestoreAsync(ChefBotDbContext db, CancellationToken cancellationToken)
        {
            var adjust = prepare;
            if (beforeRestore is not null)
            {
                adjust += await beforeRestore(db, cancellationToken);
            }

            return new Rows(row, adjust);
        }

        public override Task ClearAsync(ChefBotDbContext db, CancellationToken cancellationToken) =>
            db.Set<TEntity>().ExecuteDeleteAsync(cancellationToken);

        private sealed class Rows(JsonTypeInfo<TEntity> row, Action<TEntity>? prepare) : BackupRows
        {
            public override async Task InsertAsync(BackupFileReader reader, ChefBotDbContext db, CancellationToken cancellationToken)
            {
                var rows = 0;
                var bytes = 0L;
                await foreach (var entity in reader.RowsAsync(row, cancellationToken))
                {
                    prepare?.Invoke(entity);
                    db.Add(entity);
                    rows++;
                    bytes += reader.RowBytes;
                    if (rows >= BatchRows || bytes >= BatchBytes)
                    {
                        await SaveAsync(db, cancellationToken);
                        rows = 0;
                        bytes = 0;
                    }
                }

                await SaveAsync(db, cancellationToken);
            }

            /// <summary>Inserts the batch and lets it go, so the next one starts from nothing.</summary>
            private static async Task SaveAsync(ChefBotDbContext db, CancellationToken cancellationToken)
            {
                await db.SaveChangesAsync(cancellationToken);
                db.ChangeTracker.Clear();
            }
        }
    }
}
