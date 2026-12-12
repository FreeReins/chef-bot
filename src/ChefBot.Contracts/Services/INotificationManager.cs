using ChefBot.Contracts.Messages;

namespace ChefBot.Contracts.Services;

/// <summary>Each person's inbox, and the reminders and announcements sent to the notification webhook.</summary>
public interface INotificationManager
{
    /// <summary>A person's inbox: the newest messages, newest first, and how many are unread.</summary>
    Task<InboxResponse> GetInboxAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>
    /// Adds a note from the web page to a person's own inbox, unread. Only the newest messages are kept. Publishes
    /// <see cref="InboxChanged"/>.
    /// </summary>
    /// <exception cref="RuleViolationException">The text is blank or too long.</exception>
    Task<InboxResponse> AddInboxNoteAsync(Guid userId, InboxNoteRequest request, CancellationToken cancellationToken);

    /// <summary>Marks everything in a person's inbox read. Publishes <see cref="InboxChanged"/>.</summary>
    Task<InboxResponse> MarkInboxReadAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Empties a person's inbox. Publishes <see cref="InboxChanged"/>.</summary>
    Task<InboxResponse> ClearInboxAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>
    /// Tells everyone in their inbox that the weekly schedule staged a plan. Plans staged by a person are left out:
    /// the page told them already. Handling the same message twice adds nothing.
    /// </summary>
    Task AnnouncePlanStagedAsync(PlanStaged message, Guid messageId, CancellationToken cancellationToken);

    Task<NotificationSettingsResponse> GetNotificationSettingsAsync(CancellationToken cancellationToken);

    /// <summary>Saves the webhook address, which reminders are wanted and when the daily ones go out.</summary>
    Task<NotificationSettingsResponse> UpdateNotificationSettingsAsync(NotificationSettingsRequest request, CancellationToken cancellationToken);

    /// <summary>Sends a sample notification so the receiving side can be checked.</summary>
    Task<DeliveryResult> SendTestNotificationAsync(CancellationToken cancellationToken);

    /// <summary>Announces a newly staged plan.</summary>
    /// <exception cref="TransientDeliveryException">The webhook is unreachable for now; try again later.</exception>
    Task<ReminderRun> SendPlanReadyAsync(PlanStaged staged, CancellationToken cancellationToken);

    /// <summary>
    /// Queues today's reminders now, whatever the time, and marks today's as done in the same step. Each one is
    /// delivered on its own (<see cref="SendReminderAsync"/>); <see cref="ReminderRun.Sent"/> lists the ones queued.
    /// </summary>
    Task<ReminderRun> SendTodayAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Delivers one queued reminder once Planning has said what the plan still needs, worded as things are now;
    /// nothing when it no longer applies.
    /// </summary>
    /// <exception cref="TransientDeliveryException">The webhook is unreachable for now; try again later.</exception>
    Task<ReminderRun> SendReminderAsync(PlanNeedsWorkedOut needs, CancellationToken cancellationToken);

    /// <summary>Announces new achievement tiers and chef ranks, when the household wants that.</summary>
    /// <exception cref="TransientDeliveryException">The webhook is unreachable for now; try again later.</exception>
    Task<ReminderRun> SendAchievementsAsync(AchievementsUnlocked unlocked, CancellationToken cancellationToken);

    /// <summary>
    /// Queues today's reminders if their time has come and they haven't gone out yet today (null when not due), then
    /// schedules the next check. A check that isn't the one saved as due does nothing, so only one is ever waiting.
    /// </summary>
    Task<ReminderRun?> SendDueRemindersAsync(SendDueReminders command, CancellationToken cancellationToken);
}
