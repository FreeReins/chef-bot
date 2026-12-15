using ChefBot.Contracts;
using ChefBot.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.Core.Tests.Operations;

public class NotificationDeliveryTests
{
    /// <summary>The Tuesday of the test week: the slow cooker stew is tonight.</summary>
    private static readonly DateOnly Tuesday = TestData.Sunday.AddDays(2);

    private static TestCore Kitchen()
    {
        var core = new TestCore();
        core.Clock.Now = new DateTimeOffset(Tuesday.ToDateTime(new TimeOnly(10, 0)), TimeSpan.Zero);
        core.Recipes.Rows.AddRange(TestData.Library);
        core.Plans.Rows.Add(TestData.PlanWeek(TestData.Sunday).Plan);
        core.Settings.Notifications.WebhookUrl = "https://hooks.example/chefbot";
        return core;
    }

    [Test]
    public async Task The_days_reminders_are_queued_and_marked_done_in_one_commit()
    {
        var core = Kitchen();

        var run = await core.NotificationManager().SendTodayAsync(default);

        var queued = core.Messages.Published.OfType<SendReminder>().ToList();
        await Assert.That(queued.Select(reminder => reminder.Type)).Contains(NotificationTypes.SlowCooker);
        await Assert.That(queued.All(reminder => reminder.On == Tuesday)).IsTrue();
        await Assert.That(run.Sent).IsEquivalentTo(queued.Select(reminder => reminder.Type));
        await Assert.That(core.Settings.Notifications.LastDailyRunOn).IsEqualTo(Tuesday);
        await Assert.That(core.Messages.Commits).IsEqualTo(1);
        await Assert.That(core.Webhook.Sent.Count).IsEqualTo(0);
    }

    [Test]
    public async Task Reminders_the_household_turned_off_are_not_queued()
    {
        var core = Kitchen();
        core.Settings.Notifications.SlowCooker = false;

        await core.NotificationManager().SendTodayAsync(default);

        await Assert.That(core.Messages.Published.OfType<SendReminder>().Any(reminder => reminder.Type == NotificationTypes.SlowCooker)).IsFalse();
    }

    [Test]
    public async Task A_queued_reminder_is_worded_when_it_goes_out()
    {
        var core = Kitchen();

        var run = await core.NotificationManager().SendReminderAsync(new PlanNeedsWorkedOut(NotificationTypes.SlowCooker, Tuesday, []), default);

        await Assert.That(run.Sent.Single()).IsEqualTo(NotificationTypes.SlowCooker);
        await Assert.That(core.Webhook.Sent.Single().Message.Contains(TestData.Stew.Name)).IsTrue();
    }

    [Test]
    public async Task Planning_publishes_what_the_plan_still_needs_for_a_queued_reminder()
    {
        var core = Kitchen();
        var plan = core.Plans.Rows.Single();

        await core.PlanViewManager().PublishNeedsForReminderAsync(new SendReminder(NotificationTypes.ExpiringFood, Tuesday), default);

        var needs = core.Messages.Published.OfType<PlanNeedsWorkedOut>().Single();
        await Assert.That(needs.Type).IsEqualTo(NotificationTypes.ExpiringFood);
        await Assert.That(needs.On).IsEqualTo(Tuesday);
        await Assert.That(needs.IngredientKeys).IsNotEmpty();
        await Assert.That(needs.IngredientKeys).IsEquivalentTo(TestData.Shopping.IngredientKeysStillNeeded(plan));
        await Assert.That(core.Messages.Commits).IsEqualTo(1);
    }

    [Test]
    public async Task An_expiring_food_reminder_is_worded_with_what_Planning_said_the_plan_needs()
    {
        var core = Kitchen();
        var carrots = TestData.Stocked("carrots", 3, expiresOn: Tuesday.AddDays(1));
        core.Pantry.Rows.Add(carrots);

        await core.NotificationManager().SendReminderAsync(new PlanNeedsWorkedOut(NotificationTypes.ExpiringFood, Tuesday, []), default);
        await core.NotificationManager().SendReminderAsync(new PlanNeedsWorkedOut(NotificationTypes.ExpiringFood, Tuesday, [carrots.Key]), default);

        await Assert.That(core.Webhook.Sent.Count).IsEqualTo(2);
        await Assert.That(core.Webhook.Sent[0].Message.Contains("swap a meal")).IsTrue();
        await Assert.That(core.Webhook.Sent[1].Message.Contains("swap a meal")).IsFalse();
    }

    [Test]
    public async Task A_reminder_that_no_longer_applies_is_dropped()
    {
        var core = Kitchen();

        var run = await core.NotificationManager().SendReminderAsync(new PlanNeedsWorkedOut(NotificationTypes.SlowCooker, Tuesday.AddDays(2), []), default);

        await Assert.That(run.Sent.Count).IsEqualTo(0);
        await Assert.That(core.Webhook.Sent.Count).IsEqualTo(0);
    }

    [Test]
    public async Task A_webhook_that_is_down_is_left_for_the_message_bus_to_retry()
    {
        var core = Kitchen();
        core.Webhook.Answer = new Delivery(false, "The webhook answered HTTP 503.", Transient: true);

        await Assert.That(async () => await core.NotificationManager().SendReminderAsync(new PlanNeedsWorkedOut(NotificationTypes.SlowCooker, Tuesday, []), default))
            .Throws<TransientDeliveryException>();
    }

    [Test]
    public async Task A_lasting_webhook_problem_is_reported_not_retried()
    {
        var core = Kitchen();
        core.Webhook.Answer = new Delivery(false, "The webhook answered HTTP 404.");

        var run = await core.NotificationManager().SendReminderAsync(new PlanNeedsWorkedOut(NotificationTypes.SlowCooker, Tuesday, []), default);

        await Assert.That(run.Problems.Single().Contains("404")).IsTrue();
    }

    [Test]
    public async Task New_achievements_are_announced_unless_turned_off()
    {
        var core = Kitchen();
        var unlocked = new AchievementsUnlocked([new AchievementUnlockResponse(Guid.NewGuid(), AchievementKind.Dinners, 2, core.Clock.Now)]);

        await core.NotificationManager().SendAchievementsAsync(unlocked, default);
        core.Settings.Notifications.Achievements = false;
        await core.NotificationManager().SendAchievementsAsync(unlocked, default);

        await Assert.That(core.Webhook.Sent.Single().Title).IsEqualTo("New silver badge: Weeknight Hero");
    }
}
