using ChefBot.ResourceAccess.Persistence;
using System.Text.Json;

namespace ChefBot.ResourceAccess;

/// <summary>One table in a backup file.</summary>
internal abstract class BackupTable
{
    /// <summary>The table's property in the backup file's JSON.</summary>
    public abstract string Name { get; }

    /// <summary>The stored entity the table's rows are.</summary>
    public abstract Type EntityType { get; }

    /// <summary>Writes the table's rows as the value of its property, one row in memory at a time.</summary>
    public abstract Task WriteAsync(ChefBotDbContext db, Utf8JsonWriter writer, CancellationToken cancellationToken);

    /// <summary>Reads the rows of the table <paramref name="reader"/> is on, as a restore would, and counts them.</summary>
    public abstract Task<int> CheckAsync(BackupFileReader reader, CancellationToken cancellationToken);

    /// <summary>Gets ready to restore the table, before any table is cleared, while the current rows can still be read.</summary>
    public abstract Task<BackupRows> StartRestoreAsync(ChefBotDbContext db, CancellationToken cancellationToken);

    /// <summary>Deletes every row; their children go through the database's foreign keys.</summary>
    public abstract Task ClearAsync(ChefBotDbContext db, CancellationToken cancellationToken);
}
