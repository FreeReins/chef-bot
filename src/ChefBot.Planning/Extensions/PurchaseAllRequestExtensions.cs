using ChefBot.Contracts.Messages;

namespace ChefBot.Planning.Extensions;

internal static class PurchaseAllRequestExtensions
{
    /// <summary>Whether something bought at <paramref name="store"/> is wanted: everything when no store is asked for.</summary>
    public static bool Includes(this PurchaseAllRequest request, string store) =>
        request.Store is null || string.Equals(store, request.Store.Trim(), StringComparison.OrdinalIgnoreCase);
}
