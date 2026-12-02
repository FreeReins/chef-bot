using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.ResourceAccess.Contracts.Services;

/// <summary>Delivers notifications to the webhook.</summary>
public interface INotificationAccess
{
    /// <summary>Posts a notification as JSON. Failures are reported in the result, never thrown.</summary>
    Task<Delivery> SendAsync(string webhookUrl, Notification notification, CancellationToken cancellationToken);
}
