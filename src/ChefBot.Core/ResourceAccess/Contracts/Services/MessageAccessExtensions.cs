namespace ChefBot.Core.ResourceAccess.Contracts.Services;

/// <summary>Shortcuts over <see cref="IMessageAccess"/>.</summary>
internal static class MessageAccessExtensions
{
    /// <summary>Queues each event in order, then saves the database changes and sends them together.</summary>
    public static async Task CommitAsync(this IMessageAccess messages, CancellationToken cancellationToken, params object[] events)
    {
        foreach (var message in events)
        {
            await messages.PublishAsync(message);
        }

        await messages.CommitAsync(cancellationToken);
    }
}
