using ChefBot.ResourceAccess.Persistence;

namespace ChefBot.ResourceAccess;

/// <summary>A table being restored from a backup file.</summary>
internal abstract class BackupRows
{
    /// <summary>
    /// Inserts the rows of the table <paramref name="reader"/> is on, saving them in batches so only a batch is in
    /// memory. The caller's transaction makes the restore all or nothing.
    /// </summary>
    public abstract Task InsertAsync(BackupFileReader reader, ChefBotDbContext db, CancellationToken cancellationToken);
}
