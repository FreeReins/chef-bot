using ChefBot.Contracts;
using ChefBot.Contracts.Messages;
using ChefBot.Contracts.Services;
using ChefBot.Operations.Engines;
using ChefBot.Operations.Mapping;
using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;
using ChefBot.Utilities;

namespace ChefBot.Operations.Managers;

/// <inheritdoc cref="INotificationManager"/>
internal sealed class NotificationManager(
    IAccountAccess accounts,
    IInboxAccess inbox,
    INotificationSettingsAccess notificationSettings,
    IAdvancedSettingsAccess advancedSettings,
    IFeatureSettingsAccess featureSettings,
    IPlanAccess plans,
    IPantryAccess pantry,
    INotificationAccess webhook,
    IMessageAccess messages,
    NotificationEngine notifications,
    OperationsValidationEngine operationsValidation,
    TimeProvider clock) : INotificationManager
{
    /// <summary>How many messages each person keeps. Older ones are dropped as new ones arrive.</summary>
    internal const int InboxSize = 50;

    /// <summary>The <see cref="PlanStaged.Trigger"/> for a plan the weekly schedule staged.</summary>
    private const string ScheduleTrigger = "schedule";

    // ---------- inbox ----------

    public async Task<InboxResponse> GetInboxAsync(Guid userId, CancellationToken cancellationToken) =>
        Describe(await inbox.ListAsync(userId, cancellationToken));

    public async Task<InboxResponse> AddInboxNoteAsync(Guid userId, InboxNoteRequest request, CancellationToken cancellationToken)
    {
        var text = operationsValidation.InboxNote(request.Text);
        await operationsValidation.UserAsync(userId, cancellationToken);
        await AddAsync(userId, text, InboxSource.Page, sourceId: null, cancellationToken);
        await messages.CommitAsync(cancellationToken, new InboxChanged(userId));
        return await GetInboxAsync(userId, cancellationToken);
    }

    public async Task<InboxResponse> MarkInboxReadAsync(Guid userId, CancellationToken cancellationToken)
    {
        await inbox.MarkReadAsync(userId, clock.GetUtcNow(), cancellationToken);
        await messages.CommitAsync(cancellationToken, new InboxChanged(userId));
        return await GetInboxAsync(userId, cancellationToken);
    }

    public async Task<InboxResponse> ClearInboxAsync(Guid userId, CancellationToken cancellationToken)
    {
        await inbox.ClearAsync(userId, cancellationToken);
        await messages.CommitAsync(cancellationToken, new InboxChanged(userId));
        return new InboxResponse([], 0);
    }

    public async Task AnnouncePlanStagedAsync(PlanStaged message, Guid messageId, CancellationToken cancellationToken)
    {
        if (message.Trigger != ScheduleTrigger)
        {
            return;
        }

        var added = false;
        foreach (var user in await accounts.ListUsersAsync(cancellationToken))
        {
            var alreadyAdded = await inbox.HasSourceAsync(user.Id, messageId, cancellationToken);
            if (alreadyAdded)
            {
                continue;
            }

            await AddAsync(user.Id, "The weekly schedule made a new plan. Review it on the Plan tab, then confirm it.", InboxSource.Plan, messageId, cancellationToken);
            added = true;
        }

        if (added)
        {
            await messages.CommitAsync(cancellationToken, new InboxChanged(null));
        }
    }

    // ---------- webhook ----------

    public async Task<NotificationSettingsResponse> GetNotificationSettingsAsync(CancellationToken cancellationToken) =>
        (await notificationSettings.GetNotificationsAsync(cancellationToken)).ToResponse();

    public async Task<NotificationSettingsResponse> UpdateNotificationSettingsAsync(NotificationSettingsRequest request, CancellationToken cancellationToken)
    {
        var url = operationsValidation.Webhook(request.WebhookUrl);
        var time = request.DailyTime.ToSavedDailyTime();

        var current = await notificationSettings.GetNotificationsAsync(cancellationToken);
        current.WebhookUrl = url;
        current.PlanReady = request.PlanReady;
        current.SlowCooker = request.SlowCooker;
        current.MealsToday = request.MealsToday;
        current.ExpiringFood = request.ExpiringFood;
        current.Shopping = request.Shopping;
        current.Achievements = request.Achievements;
        current.DailyTime = time;
        await ScheduleRemindersAsync(current);
        await notificationSettings.SaveNotificationsAsync(current, cancellationToken);
        await messages.CommitAsync(cancellationToken);
        return current.ToResponse();
    }

    public async Task<DeliveryResult> SendTestNotificationAsync(CancellationToken cancellationToken)
    {
        if (!(await featureSettings.GetFeaturesAsync(cancellationToken)).Notifications)
        {
            return new DeliveryResult(false, "Notifications are turned off. Turn them on under Settings, Features.");
        }

        var current = await notificationSettings.GetNotificationsAsync(cancellationToken);
        if (current.WebhookUrl.Length == 0)
        {
            return new DeliveryResult(false, "Enter a webhook address and save it first.");
        }

        return (await webhook.SendAsync(current.WebhookUrl, notifications.Test(), cancellationToken)).ToResponse();
    }

    public async Task<ReminderRun> SendPlanReadyAsync(PlanStaged staged, CancellationToken cancellationToken)
    {
        // The plan may have been replaced or cleared since it was staged.
        var plan = await plans.FindAsync(staged.PlanId, cancellationToken);
        if (plan is null)
        {
            return new ReminderRun([], []);
        }

        return await DeliverAsync(notifications.PlanReady(plan, staged.Trigger), cancellationToken);
    }

    public async Task<ReminderRun> SendTodayAsync(CancellationToken cancellationToken)
    {
        var current = await notificationSettings.GetNotificationsAsync(cancellationToken);
        var run = await QueueTodayAsync(current, cancellationToken);
        await ScheduleRemindersAsync(current);
        await notificationSettings.SaveNotificationsAsync(current, cancellationToken);
        await messages.CommitAsync(cancellationToken);
        return run;
    }

    public async Task<ReminderRun> SendReminderAsync(PlanNeedsWorkedOut needs, CancellationToken cancellationToken)
    {
        // Worded now, so it says what is true when it goes out; dropped if it no longer applies.
        var daily = await DailyAsync(needs.On, needs.IngredientKeys, cancellationToken);
        var reminder = daily.FirstOrDefault(reminder => reminder.Type == needs.Type);
        if (reminder is null)
        {
            return new ReminderRun([], []);
        }

        return await DeliverAsync(reminder, cancellationToken);
    }

    public async Task<ReminderRun> SendAchievementsAsync(AchievementsUnlocked unlocked, CancellationToken cancellationToken)
    {
        // Checked again here, since this may have waited for the webhook while someone turned achievements off.
        if (unlocked.Unlocks.Count == 0 || !(await featureSettings.GetFeaturesAsync(cancellationToken)).Achievements)
        {
            return new ReminderRun([], []);
        }

        return await DeliverAsync(notifications.Achievements(unlocked.Unlocks), cancellationToken);
    }

    public async Task<ReminderRun?> SendDueRemindersAsync(SendDueReminders command, CancellationToken cancellationToken)
    {
        var current = await notificationSettings.GetNotificationsAsync(cancellationToken);
        if (command.DueAt is not null && command.DueAt != current.RemindersDueAt)
        {
            return null; // a newer check was scheduled, after a settings change or a restart
        }

        ReminderRun? run = null;
        if (current.DailyTime.IsDailyRunDue(current.LastDailyRunOn, clock.GetLocalNow()))
        {
            run = await QueueTodayAsync(current, cancellationToken);
        }

        await ScheduleRemindersAsync(current);
        await notificationSettings.SaveNotificationsAsync(current, cancellationToken);
        await messages.CommitAsync(cancellationToken);
        return run;
    }

    private static InboxResponse Describe(List<InboxEntry> entries) => new(
        entries.Select(entry => new InboxEntryResponse(entry.Id, entry.Text, entry.Source, entry.CreatedAt, entry.ReadAt is not null)).ToList(),
        entries.Count(entry => entry.ReadAt is null));

    /// <summary>Adds an unread message, then drops the oldest past <see cref="InboxSize"/>.</summary>
    private async Task AddAsync(Guid userId, string text, InboxSource source, Guid? sourceId, CancellationToken cancellationToken)
    {
        await inbox.AddAsync(
            new InboxEntry { UserId = userId, Text = text, Source = source, SourceId = sourceId, CreatedAt = clock.GetUtcNow() },
            cancellationToken);
        var dropped = (await inbox.ListAsync(userId, cancellationToken)).Skip(InboxSize).Select(entry => entry.Id).ToList();
        if (dropped.Count > 0)
        {
            await inbox.RemoveAsync(userId, dropped, cancellationToken);
        }
    }

    /// <summary>Queues today's wanted reminders and marks today as done, all saved by the caller's one commit.</summary>
    private async Task<ReminderRun> QueueTodayAsync(NotificationSettings current, CancellationToken cancellationToken)
    {
        var today = clock.Today();
        List<Notification> queued = [];
        if (current.WebhookUrl.Length > 0 && (await featureSettings.GetFeaturesAsync(cancellationToken)).Notifications)
        {
            // Only which reminders apply is needed here, and that doesn't depend on what the plan needs: each is
            // worded when delivered, after Planning has said (PlanNeedsWorkedOut).
            var daily = await DailyAsync(today, plannedKeys: [], cancellationToken);
            queued = daily.Where(reminder => notifications.IsWanted(current, reminder.Type)).ToList();
        }

        foreach (var reminder in queued)
        {
            await messages.PublishAsync(new SendReminder(reminder.Type, today));
        }

        // Marked done in the same commit that queues them, so each goes out once, even after a crash.
        current.LastDailyRunOn = today;
        return new ReminderRun(queued.Select(reminder => reminder.Type).ToList(), []);
    }

    /// <summary>
    /// Schedules the next reminder check, replacing any scheduled before: only the one saved as due is acted on.
    /// Saved with <paramref name="current"/> by the caller's commit.
    /// </summary>
    private async Task ScheduleRemindersAsync(NotificationSettings current)
    {
        var next = current.DailyTime.NextDailyCheck(current.LastDailyRunOn, clock.GetUtcNow(), clock.LocalTimeZone);
        current.RemindersDueAt = next;
        await messages.ScheduleAsync(new SendDueReminders(next), next);
    }

    private async Task<IReadOnlyList<Notification>> DailyAsync(
        DateOnly day, IReadOnlyCollection<string> plannedKeys, CancellationToken cancellationToken) =>
        notifications.Daily(
            await plans.FindCurrentAsync(day, cancellationToken),
            await pantry.ListAsync(cancellationToken),
            day,
            (await advancedSettings.GetAdvancedAsync(cancellationToken)).ExpiringSoonDays,
            plannedKeys);

    /// <summary>
    /// Sends one notification to the webhook, if one is set and the household wants this kind.
    /// </summary>
    /// <exception cref="TransientDeliveryException">
    /// The webhook couldn't be reached or had a server error, so the message bus tries again later. Other failures,
    /// such as a wrong address, won't get better by waiting, so they are only reported.
    /// </exception>
    private async Task<ReminderRun> DeliverAsync(Notification notification, CancellationToken cancellationToken)
    {
        if (!(await featureSettings.GetFeaturesAsync(cancellationToken)).Notifications)
        {
            return new ReminderRun([], []); // turned off since this was queued
        }

        var current = await notificationSettings.GetNotificationsAsync(cancellationToken);
        if (current.WebhookUrl.Length == 0 || !notifications.IsWanted(current, notification.Type))
        {
            return new ReminderRun([], []);
        }

        var result = await webhook.SendAsync(current.WebhookUrl, notification, cancellationToken);
        if (result.Delivered)
        {
            return new ReminderRun([notification.Type], []);
        }

        return result.Transient
            ? throw new TransientDeliveryException($"{notification.Type}: {result.Problem}")
            : new ReminderRun([], [$"{notification.Type}: {result.Problem}"]);
    }
}
