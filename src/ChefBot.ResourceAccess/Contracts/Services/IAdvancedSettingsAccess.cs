using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.ResourceAccess.Contracts.Services;

/// <summary>Repeats, expiring food, perishables and the course words. Defaults are returned when none are saved yet.</summary>
public interface IAdvancedSettingsAccess
{
    /// <summary>Repeats, expiring food, perishables and the course words, or the defaults when never saved.</summary>
    Task<AdvancedSettings> GetAdvancedAsync(CancellationToken cancellationToken);

    Task SaveAdvancedAsync(AdvancedSettings settings, CancellationToken cancellationToken);
}
