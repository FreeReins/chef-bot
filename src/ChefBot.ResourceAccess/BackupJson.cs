using System.Text.Json;
using System.Text.Json.Serialization;
using ChefBot.ResourceAccess.Persistence;

namespace ChefBot.ResourceAccess;

/// <summary>The backup file's JSON shape, made at build time.</summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(List<RecipeEntity>))]
[JsonSerializable(typeof(List<RecipeImageDataEntity>))]
[JsonSerializable(typeof(List<MealPlanEntity>))]
[JsonSerializable(typeof(List<PantryItemEntity>))]
[JsonSerializable(typeof(List<ManualShoppingItemEntity>))]
[JsonSerializable(typeof(List<UserEntity>))]
[JsonSerializable(typeof(List<SecuritySettingsEntity>))]
[JsonSerializable(typeof(List<NotificationSettingsEntity>))]
[JsonSerializable(typeof(List<BackupSettingsEntity>))]
[JsonSerializable(typeof(List<ScheduleStateEntity>))]
[JsonSerializable(typeof(List<GroceryStoreEntity>))]
[JsonSerializable(typeof(List<PlanStyleEntity>))]
[JsonSerializable(typeof(List<ShoppingTargetEntity>))]
[JsonSerializable(typeof(List<CalendarFeedEntity>))]
[JsonSerializable(typeof(List<FoodMomentEntity>))]
[JsonSerializable(typeof(List<AchievementUnlockEntity>))]
[JsonSerializable(typeof(List<RecipeFavouriteEntity>))]
[JsonSerializable(typeof(List<RecipeReviewEntity>))]
[JsonSerializable(typeof(List<PlannerSettingsEntity>))]
[JsonSerializable(typeof(List<AdvancedSettingsEntity>))]
[JsonSerializable(typeof(List<CalendarSettingsEntity>))]
[JsonSerializable(typeof(List<AiModelEntity>))]
[JsonSerializable(typeof(List<AiRouteEntity>))]
[JsonSerializable(typeof(List<RecipeSuggestionEntity>))]
[JsonSerializable(typeof(List<CookbookEntity>))]
[JsonSerializable(typeof(List<InboxEntryEntity>))]
[JsonSerializable(typeof(List<RecipeFeedEntity>))]
[JsonSerializable(typeof(List<FeatureSettingsEntity>))]
[JsonSerializable(typeof(BackupOutline))]
internal sealed partial class BackupJson : JsonSerializerContext;
