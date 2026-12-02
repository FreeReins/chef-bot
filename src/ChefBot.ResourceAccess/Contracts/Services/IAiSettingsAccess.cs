using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.ResourceAccess.Contracts.Services;

/// <summary>The AI models an admin set up, with their API keys, and which tasks go to which model.</summary>
public interface IAiSettingsAccess
{
    /// <summary>The AI models in their saved order and the tasks sent to a model other than the default. Empty when none are set up.</summary>
    Task<AiSettings> GetAiAsync(CancellationToken cancellationToken);

    /// <summary>Makes the saved AI models and routes exactly these, models matched by id: others are removed.</summary>
    Task SaveAiAsync(AiSettings ai, CancellationToken cancellationToken);
}
