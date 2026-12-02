using ChefBot.ResourceAccess.Persistence;

namespace ChefBot.ResourceAccess;

/// <summary>A table's rows read from a backup file, waiting to be restored.</summary>
internal abstract class BackupRows
{
    /// <summary>Runs before any table is cleared, while the current rows can still be read.</summary>
    public abstract Task BeforeRestoreAsync(ChefBotDbContext db, CancellationToken cancellationToken);

    /// <summary>Adds the rows to the context, to be inserted on save.</summary>
    public abstract void AddTo(ChefBotDbContext db);
}
