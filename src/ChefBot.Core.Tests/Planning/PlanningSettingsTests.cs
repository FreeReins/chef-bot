using ChefBot.Contracts;
using ChefBot.Contracts.Messages;
using ChefBot.Planning.Engines;
using ChefBot.Operations.Engines;
using ChefBot.ResourceAccess;
using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ChefBot.Core.Tests.Planning;

/// <summary>The settings saved in the app: people, the weekly schedule, leftovers, calendar times and the advanced ones.</summary>
public class PlanningSettingsTests
{
    /// <summary>A Saturday morning, after the default schedule time (Saturday 09:00).</summary>
    private static readonly DateTimeOffset SaturdayTen = new(2026, 11, 14, 10, 0, 0, TimeSpan.Zero);

    private static readonly DateOnly NextSunday = new(2026, 11, 15);

    private static readonly Uri Site = new("https://chefbot.local:8443/");

    private static TestCore WithLibrary()
    {
        var core = new TestCore();
        core.Clock.Now = SaturdayTen;
        core.Recipes.Rows.AddRange(TestData.Library);
        return core;
    }

    private static PlannerSettingsRequest Planning(int people, int maxLeftoverDays = 3, bool scheduleEnabled = true, string time = "09:00") =>
        new(people, scheduleEnabled, DayOfWeek.Saturday, time, maxLeftoverDays);

    [Test]
    public async Task A_plan_for_one_person_makes_single_portions_and_dinners_cover_their_leftovers()
    {
        var core = WithLibrary();
        core.Settings.Planner.People = 1;

        var plan = await core.PlanManager().StageAsync(new StagePlanRequest(), default);
        var stored = core.Plans.Rows.Single();

        await Assert.That(stored.People).IsEqualTo(1);
        await Assert.That(plan.Meals.Where(meal => meal.Slot == MealSlot.Breakfast).All(meal => meal.Portions == 1)).IsTrue();
        foreach (var dinner in stored.Meals.Where(meal => meal.Slot == MealSlot.Dinner))
        {
            var lunches = stored.Meals.Count(meal => meal.LeftoverOfMealId == dinner.Id);
            await Assert.That(dinner.Portions).IsEqualTo(1 + lunches);
        }

        await Assert.That(stored.Meals.Any(meal => meal.Slot == MealSlot.Dinner && meal.Portions == 3)).IsTrue();
    }

    [Test]
    public async Task Changing_the_people_resizes_staged_weeks_but_not_confirmed_ones()
    {
        var core = WithLibrary();
        var plans = core.PlanManager();
        var planSettings = core.PlanSettingsManager();
        var confirmed = await plans.StageAsync(new StagePlanRequest(), default);
        await plans.ConfirmAsync(confirmed.Id, default);
        var staged = await plans.StageAsync(new StagePlanRequest(NextSunday.AddDays(7)), default);
        var shoppingBefore = core.Plans.Rows.Single(plan => plan.Id == staged.Id).ShoppingItems.Sum(item => item.Quantity ?? 0);

        var saved = await planSettings.SavePlannerSettingsAsync(Planning(people: 4), default);
        await core.HandleEventsAsync();

        var resized = core.Plans.Rows.Single(plan => plan.Id == staged.Id);
        var kept = core.Plans.Rows.Single(plan => plan.Id == confirmed.Id);
        await Assert.That(saved.People).IsEqualTo(4);
        await Assert.That(saved.IsSaved).IsTrue();
        await Assert.That(resized.People).IsEqualTo(4);
        await Assert.That(resized.Meals.Where(meal => meal.Slot == MealSlot.Breakfast).All(meal => meal.Portions == 4)).IsTrue();
        await Assert.That(resized.ShoppingItems.Sum(item => item.Quantity ?? 0) > shoppingBefore).IsTrue();
        await Assert.That(kept.People).IsEqualTo(PlannerSettings.DefaultPeople);
        await Assert.That(kept.Meals.Where(meal => meal.Slot == MealSlot.Breakfast).All(meal => meal.Portions == 2)).IsTrue();
    }

    [Test]
    public async Task A_switched_off_schedule_stages_nothing_and_says_so()
    {
        var core = WithLibrary();
        var planSettings = core.PlanSettingsManager();

        var saved = await planSettings.SavePlannerSettingsAsync(Planning(people: 2, scheduleEnabled: false), default);
        await planSettings.CheckWeeklyScheduleAsync(new CheckWeeklySchedule(), default);

        await Assert.That(saved.NextStaging).IsNull();
        await Assert.That(await planSettings.NextScheduledStagingAsync(default)).IsNull();
        await Assert.That(core.Plans.Rows.Count).IsEqualTo(0);
    }

    [Test]
    public async Task The_saved_schedule_time_decides_when_the_week_is_due()
    {
        var later = new PlannerSettings { ScheduleDay = DayOfWeek.Saturday, ScheduleTime = "11:00" };

        await Assert.That(new ScheduleEngine().ScheduledWeekDue(later, SaturdayTen, null) is null).IsTrue();
        await Assert.That(new ScheduleEngine().ScheduledWeekDue(later, SaturdayTen.AddHours(1), null)).IsEqualTo(NextSunday);
    }

    [Test]
    public async Task No_leftover_days_plans_no_leftover_lunches()
    {
        var core = WithLibrary();
        core.Settings.Planner.MaxLeftoverDays = 0;

        await core.PlanManager().StageAsync(new StagePlanRequest(), default);

        await Assert.That(core.Plans.Rows.Single().Meals.Any(meal => meal.IsLeftover)).IsFalse();
    }

    [Test]
    public async Task Planning_settings_out_of_range_are_refused()
    {
        var core = new TestCore();
        var planSettings = core.PlanSettingsManager();

        await Assert.That(await TestData.Caught<RuleViolationException>(() => planSettings.SavePlannerSettingsAsync(Planning(people: 0), default))).IsNotNull();
        await Assert.That(await TestData.Caught<RuleViolationException>(() => planSettings.SavePlannerSettingsAsync(Planning(people: 2, time: "9am"), default))).IsNotNull();
        await Assert.That(await TestData.Caught<RuleViolationException>(() => planSettings.SavePlannerSettingsAsync(Planning(people: 2, maxLeftoverDays: 5), default))).IsNotNull();
    }

    [Test]
    public async Task Leftovers_can_keep_for_four_days()
    {
        var saved = await new TestCore().PlanSettingsManager().SavePlannerSettingsAsync(Planning(people: 2, maxLeftoverDays: 4), default);

        await Assert.That(saved.MaxLeftoverDays).IsEqualTo(4);
    }

    [Test]
    public async Task Leftover_days_saved_under_the_old_limit_are_read_as_the_most_allowed()
    {
        // The row is already tracked, so it is found without a database.
        await using var db = new ChefBotDbContext(new DbContextOptionsBuilder<ChefBotDbContext>().UseNpgsql("Host=unused").Options);
        db.Add(new PlannerSettingsEntity { People = 3, MaxLeftoverDays = 7 });

        var settings = await new PlannerSettingsAccess(db).GetPlannerAsync(default);

        await Assert.That(settings.MaxLeftoverDays).IsEqualTo(PlannerSettings.LongestLeftoverDays);
        await Assert.That(settings.People).IsEqualTo(3);
    }

    [Test]
    public async Task The_calendar_feed_uses_the_saved_meal_times()
    {
        var core = WithLibrary();
        var plans = core.PlanManager();
        var planSettings = core.PlanSettingsManager();
        await planSettings.StartCalendarFeedAsync(Site, default);
        var plan = await plans.StageAsync(new StagePlanRequest(), default);
        await plans.ConfirmAsync(plan.Id, default);

        await planSettings.SaveCalendarTimesAsync(new CalendarTimesRequest("07:00", "12:00", "19:15", 60, 0), default);
        var feed = await planSettings.GetCalendarAsync(core.Settings.CalendarFeed.Token, Site, default);

        await Assert.That(feed).Contains($"DTSTART:{NextSunday:yyyyMMdd}T191500");
        await Assert.That(feed).Contains($"DTEND:{NextSunday:yyyyMMdd}T201500");
        await Assert.That(feed).DoesNotContain("BEGIN:VALARM");
        await Assert.That(await TestData.Caught<RuleViolationException>(
            () => planSettings.SaveCalendarTimesAsync(new CalendarTimesRequest("07:00", "12:00", "19:15", 1, 0), default))).IsNotNull();
    }

    [Test]
    public async Task An_import_sorts_recipes_with_the_saved_course_words()
    {
        var core = new TestCore();
        core.Settings.Advanced.Words.SweetWords.Add("pudding");

        await core.RecipeImportManager().ImportFileAsync(
            new ImportFileRequest("pudding.json", """[{"name": "Rice Pudding", "keywords": "Pudding", "recipeIngredient": ["1 cup brown rice"]}]"""),
            default);

        await Assert.That(core.Recipes.Rows.Single().Course).IsEqualTo(RecipeCourse.Sweet);
    }

    [Test]
    public async Task Advanced_settings_left_out_go_back_to_their_defaults_and_words_are_tidied()
    {
        var defaults = new AdvancedSettings();

        var reset = new TestCore().Make<OperationsValidationEngine>().Advanced(new AdvancedSettingsRequest(null, null, null, null));
        var tidied = new TestCore().Make<OperationsValidationEngine>().Advanced(new AdvancedSettingsRequest(
            14, 5, null, new CourseWords(null, null, [" Pudding ", "pudding", ""], null, null, null, ["Dinner"])));

        await Assert.That(reset.AvoidRepeatDays).IsEqualTo(defaults.AvoidRepeatDays);
        await Assert.That(string.Join(", ", reset.Words.SweetWords)).IsEqualTo(string.Join(", ", defaults.Words.SweetWords));
        await Assert.That(tidied.AvoidRepeatDays).IsEqualTo(14);
        await Assert.That(tidied.PerishableWithinDays).IsEqualTo(defaults.PerishableWithinDays);
        await Assert.That(string.Join(", ", tidied.Words.SweetWords)).IsEqualTo("pudding");
        await Assert.That(string.Join(", ", tidied.Words.MainWords)).IsEqualTo("dinner");
        await Assert.That(string.Join(", ", tidied.Words.BreakfastWords)).IsEqualTo(string.Join(", ", defaults.Words.BreakfastWords));
        await Assert.That(await TestData.Caught<RuleViolationException>(() =>
        {
            new TestCore().Make<OperationsValidationEngine>().Advanced(new AdvancedSettingsRequest(null, null, 0, null));
            return Task.CompletedTask;
        })).IsNotNull();
    }

    [Test]
    public async Task Repeats_are_avoided_for_the_saved_number_of_days()
    {
        var core = WithLibrary();
        var plans = core.PlanManager();
        var first = await plans.StageAsync(new StagePlanRequest(), default);
        var firstDinners = first.Meals.Where(meal => meal.Slot == MealSlot.Dinner).Select(meal => meal.RecipeId).ToHashSet();

        core.Settings.Advanced.AvoidRepeatDays = 0;
        var next = await plans.StageAsync(new StagePlanRequest(NextSunday.AddDays(7)), default);

        // With no days to avoid, last week's recipes are allowed again; the library is small enough that some come back.
        await Assert.That(next.Meals.Any(meal => meal.Slot == MealSlot.Dinner && firstDinners.Contains(meal.RecipeId))).IsTrue();
    }
}
