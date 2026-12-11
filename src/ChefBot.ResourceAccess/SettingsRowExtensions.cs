using ChefBot.ResourceAccess.Persistence;

namespace ChefBot.ResourceAccess;

/// <summary>The settings tables that hold a single row: finding it, and saving over it or adding it.</summary>
internal static class SettingsRowExtensions
{
    /// <summary>The single row of a settings table, if one has been saved (or added earlier in this request).</summary>
    /// <remarks>Every settings row has Id 1; looking it up by key also finds a row added but not yet saved.</remarks>
    public static async Task<TRow?> FindSettingsRowAsync<TRow>(this ChefBotDbContext db, CancellationToken cancellationToken)
        where TRow : class =>
        await db.Set<TRow>().FindAsync([1], cancellationToken);

    public static async Task SaveSettingsRowAsync<TRow>(this ChefBotDbContext db, TRow fresh, CancellationToken cancellationToken)
        where TRow : class
    {
        var tracked = await db.FindSettingsRowAsync<TRow>(cancellationToken);
        if (tracked is not null)
        {
            db.CopyInto(tracked, fresh);
        }
        else
        {
            db.Set<TRow>().Add(fresh);
        }
    }
}
