using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;
using ChefBot.ResourceAccess.Persistence;

namespace ChefBot.ResourceAccess;

/// <inheritdoc cref="INotificationSettingsAccess"/>
internal sealed class NotificationSettingsAccess(ChefBotDbContext db) : INotificationSettingsAccess
{
    public async Task<NotificationSettings> GetNotificationsAsync(CancellationToken cancellationToken) =>
        await db.FindSettingsRowAsync<NotificationSettingsEntity>(cancellationToken) is { } row
            ? row.ToContract()
            : new NotificationSettings();

    public Task SaveNotificationsAsync(NotificationSettings settings, CancellationToken cancellationToken) =>
        db.SaveSettingsRowAsync(settings.ToEntity(), cancellationToken);
}
