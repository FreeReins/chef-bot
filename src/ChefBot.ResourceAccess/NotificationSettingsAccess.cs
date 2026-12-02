using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;
using ChefBot.ResourceAccess.Persistence;

namespace ChefBot.ResourceAccess;

/// <inheritdoc cref="INotificationSettingsAccess"/>
internal sealed class NotificationSettingsAccess(ChefBotDbContext db) : INotificationSettingsAccess
{
    public async Task<NotificationSettings> GetNotificationsAsync(CancellationToken cancellationToken) =>
        await SettingsRows.FindAsync<NotificationSettingsEntity>(db, cancellationToken) is { } row
            ? row.ToContract()
            : new NotificationSettings();

    public Task SaveNotificationsAsync(NotificationSettings settings, CancellationToken cancellationToken) =>
        SettingsRows.SaveAsync(db, settings.ToEntity(), cancellationToken);
}
