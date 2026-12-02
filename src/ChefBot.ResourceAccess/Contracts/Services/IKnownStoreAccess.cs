using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.ResourceAccess.Contracts.Services;

/// <summary>The well-known stores offered when choosing where to shop.</summary>
public interface IKnownStoreAccess
{
    IReadOnlyList<KnownStore> All();
}
