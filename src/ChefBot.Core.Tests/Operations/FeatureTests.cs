using ChefBot.Contracts;
using ChefBot.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.Core.Tests.Operations;

/// <summary>The optional features a household can turn off, under Settings, Features.</summary>
public sealed class FeatureTests
{
    [Test]
    public async Task FeaturesAreOnUntilSomeoneTurnsThemOff()
    {
        var core = new TestCore();

        await Assert.That((await core.MaintenanceManager().GetFeaturesAsync(default)).FoodWasteTips).IsTrue();

        var saved = await core.MaintenanceManager().SaveFeaturesAsync(new FeaturesRequest(FoodWasteTips: false), default);

        await Assert.That(saved.FoodWasteTips).IsFalse();
        await Assert.That((await core.MaintenanceManager().GetFeaturesAsync(default)).FoodWasteTips).IsFalse();
    }

    [Test]
    public async Task AFeatureLeftOutOfTheRequestStaysAsItIs()
    {
        var core = new TestCore();
        core.Settings.Features.FoodWasteTips = false;

        var saved = await core.MaintenanceManager().SaveFeaturesAsync(new FeaturesRequest(), default);

        await Assert.That(saved.FoodWasteTips).IsFalse();
    }

    [Test]
    public async Task EachFeatureIsSavedAsItsOwn()
    {
        foreach (var feature in typeof(FeaturesRequest).GetProperties().Where(property => property.PropertyType == typeof(bool?)))
        {
            var core = new TestCore();
            var request = new FeaturesRequest();
            feature.SetValue(request, false);

            await core.MaintenanceManager().SaveFeaturesAsync(request, default);
            var saved = await core.MaintenanceManager().GetFeaturesAsync(default);

            var off = typeof(FeaturesResponse).GetProperties().Where(property => property.GetValue(saved) is false).Select(property => property.Name);
            await Assert.That(string.Join(", ", off)).IsEqualTo(feature.Name);
        }
    }

    [Test]
    public async Task TheCalendarAddressWorksAgainOnceTheFeedIsBackOn()
    {
        var core = new TestCore();
        var site = new Uri("https://chefbot.local:8443/");
        await core.PlanSettingsManager().StartCalendarFeedAsync(site, default);
        var token = core.Settings.CalendarFeed.Token;

        core.Settings.Features.CalendarFeed = false;
        var refused = await TestData.Caught<NotFoundException>(() => core.PlanSettingsManager().GetCalendarAsync(token, site, default));
        core.Settings.Features.CalendarFeed = true;

        await Assert.That(refused).IsNotNull();
        await Assert.That(await core.PlanSettingsManager().GetCalendarAsync(token, site, default)).StartsWith("BEGIN:VCALENDAR");
    }

    [Test]
    public async Task RecipeFeedsAreNotCheckedWhileOffAndCatchUpWhenTurnedOn()
    {
        var core = new TestCore();
        var due = core.Clock.GetUtcNow().AddHours(-1);
        var feed = new RecipeFeed { Url = "https://blog.example/feed", DueAt = due };
        core.RecipeFeeds.Feeds.Add(feed);
        core.Settings.Features.RecipeFeeds = false;

        await core.RecipeFeedManager().CheckDueFeedsAsync(default);
        var result = await core.RecipeFeedManager().CheckFeedAsync(new CheckRecipeFeed(feed.Id, due), default);
        var refused = await TestData.Caught<RuleViolationException>(() => core.RecipeFeedManager().CheckFeedsNowAsync(default));

        await Assert.That(result).IsNull();
        await Assert.That(refused!.Message).Contains("Settings, Features");
        await Assert.That(core.RecipeFeeds.Feeds.Single().DueAt).IsEqualTo(due);
        await Assert.That(core.Messages.Published).IsEmpty();
        await Assert.That(core.Messages.Scheduled).IsEmpty();

        await core.MaintenanceManager().SaveFeaturesAsync(new FeaturesRequest(RecipeFeeds: true), default);
        await core.MaintenanceManager().SaveFeaturesAsync(new FeaturesRequest(RecipeFeeds: true), default);
        await Assert.That(core.Messages.Published.OfType<CheckRecipeFeeds>().Count()).IsEqualTo(1);

        await core.RecipeFeedManager().CheckDueFeedsAsync(default);
        await Assert.That(core.Messages.Published.OfType<CheckRecipeFeed>().Single()).IsEqualTo(new CheckRecipeFeed(feed.Id, due));
    }

    [Test]
    public async Task AchievementsEarnedWhileOffAreKeptButNeverAnnounced()
    {
        var core = new TestCore();
        var cook = new UserAccount { Username = "sam", DisplayName = "Sam" };
        core.Accounts.Users.Add(cook);
        await core.JournalManager().CheckAchievementsAsync(null, default);
        core.Recipes.Rows.Add(TestData.Library[0]);
        core.Settings.Features.Achievements = false;

        var announced = await core.JournalManager().CheckAchievementsAsync(null, default);
        core.Settings.Features.Achievements = true;
        var later = await core.JournalManager().CheckAchievementsAsync(null, default);

        await Assert.That(announced).IsEmpty();
        await Assert.That(later).IsEmpty();
        await Assert.That(core.Messages.Published.OfType<AchievementsUnlocked>()).IsEmpty();
        await Assert.That((await core.JournalManager().GetAchievementsAsync(cook.Id, default)).Unseen).IsEmpty();
        await Assert.That((await core.Achievements.ListAsync(default)).Any(unlock => unlock.Kind == AchievementKind.FirstRecipe)).IsTrue();
    }

    [Test]
    public async Task NoModelIsAskedWhileTheAiToolsAreOff()
    {
        var core = new TestCore();
        var model = new AiModel { Name = "Claude", IsDefault = true };
        core.Settings.Ai.Models.Add(model);
        var soup = TestData.NewRecipe("Soup", RecipeCourse.Main, false, "tomato");
        core.Recipes.Rows.Add(soup);
        core.Settings.Features.AiTools = false;
        var suggestions = core.RecipeSuggestionManager();

        var asked = await TestData.Caught<RuleViolationException>(() => suggestions.SuggestDetailsAsync(soup.Id, default));
        var sweep = await TestData.Caught<RuleViolationException>(() => suggestions.StartDetailsSweepAsync(default));
        var photo = await TestData.Caught<RuleViolationException>(() => core.RecipeImportManager().ReadRecipePhotoAsync(new RecipePhotoRequest([]), default));
        var test = await TestData.Caught<RuleViolationException>(() => core.MaintenanceManager().TestAiModelAsync(model.Id, default));
        var queued = await suggestions.SuggestDetailsForSweepAsync(new SuggestRecipeDetails(soup.Id), default);

        foreach (var refused in new[] { asked, sweep, photo, test })
        {
            await Assert.That(refused!.Message).IsEqualTo("The AI tools are turned off. Turn them on under Settings, Features.");
        }

        await Assert.That(queued).IsFalse();
        await Assert.That(core.Ai.Asked).IsEmpty();
        await Assert.That(await core.MaintenanceManager().GetAiFeaturesAsync(default)).IsEqualTo(new AiFeaturesResponse(false, false));
    }

    [Test]
    public async Task ApiTokensWorkAgainOnceTheAiToolsAreBackOn()
    {
        var core = new TestCore();
        var accounts = core.AccountManager();
        var admin = await accounts.CreateFirstAdminAsync(new NewAccount("sam", "Sam", "correct horse battery"), default);
        var issued = await accounts.CreateApiTokenAsync(admin.User.Id, new CreateApiTokenRequest("Claude"), default);

        core.Settings.Features.AiTools = false;
        var whileOff = await accounts.FindApiTokenSessionAsync(issued.Token, default);
        core.Settings.Features.AiTools = true;
        var backOn = await accounts.FindApiTokenSessionAsync(issued.Token, default);

        await Assert.That(whileOff).IsNull();
        await Assert.That(backOn).IsNotNull();
    }

    [Test]
    public async Task TheShoppingListIsNotSentWhileToDoAppsAreOff()
    {
        var core = new TestCore();
        core.Settings.Features.ToDoApps = false;

        var sent = await TestData.Caught<RuleViolationException>(
            () => core.ShoppingManager().SendShoppingListAsync(new SendShoppingListRequest(Guid.NewGuid()), default));
        var tested = await TestData.Caught<RuleViolationException>(() => core.ShoppingManager().SendTestShoppingItemAsync(Guid.NewGuid(), default));

        await Assert.That(sent!.Message).Contains("To-do apps are turned off");
        await Assert.That(tested!.Message).Contains("To-do apps are turned off");
    }

    [Test]
    public async Task NothingReachesTheWebhookWhileNotificationsAreOff()
    {
        var core = new TestCore();
        core.Clock.Now = new DateTimeOffset(TestData.Sunday.AddDays(2).ToDateTime(new TimeOnly(10, 0)), TimeSpan.Zero);
        core.Recipes.Rows.AddRange(TestData.Library);
        core.Plans.Rows.Add(TestData.PlanWeek(TestData.Sunday).Plan);
        core.Settings.Notifications.WebhookUrl = "https://hooks.example/chefbot";
        core.Settings.Features.Notifications = false;
        var notifications = core.NotificationManager();

        var today = await notifications.SendTodayAsync(default);
        var test = await notifications.SendTestNotificationAsync(default);
        var unlocked = await notifications.SendAchievementsAsync(
            new AchievementsUnlocked([new AchievementUnlockResponse(Guid.NewGuid(), AchievementKind.FirstRecipe, 1, core.Clock.GetUtcNow())]), default);

        await Assert.That(today.Sent).IsEmpty();
        await Assert.That(test.Delivered).IsFalse();
        await Assert.That(unlocked.Sent).IsEmpty();
        await Assert.That(core.Messages.Published.OfType<SendReminder>()).IsEmpty();
        await Assert.That(core.Webhook.Sent).IsEmpty();
    }

    [Test]
    [Arguments(true, 1)]
    [Arguments(false, 0)]
    public async Task AQueuedAchievementIsOnlyAnnouncedWhileAchievementsAreOn(bool isOn, int sent)
    {
        var core = new TestCore();
        core.Settings.Notifications.WebhookUrl = "https://hooks.example/chefbot";
        core.Settings.Features.Achievements = isOn;

        await core.NotificationManager().SendAchievementsAsync(
            new AchievementsUnlocked([new AchievementUnlockResponse(Guid.NewGuid(), AchievementKind.FirstRecipe, 1, core.Clock.GetUtcNow())]), default);

        await Assert.That(core.Webhook.Sent.Count).IsEqualTo(sent);
    }
}
