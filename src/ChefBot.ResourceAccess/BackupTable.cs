using System.Text.Json;
using ChefBot.ResourceAccess.Persistence;

namespace ChefBot.ResourceAccess;

/// <summary>One table in a backup file.</summary>
internal abstract class BackupTable
{
    /// <summary>The table's property in the backup file's JSON.</summary>
    public abstract string Name { get; }

    /// <summary>The stored entity the table's rows are.</summary>
    public abstract Type EntityType { get; }

    /// <summary>Writes the table's rows as the value of its property.</summary>
    public abstract Task WriteAsync(ChefBotDbContext db, Utf8JsonWriter writer, CancellationToken cancellationToken);

    /// <summary>Reads the table's rows from a backup file; none when an older backup lacks the table.</summary>
    public abstract BackupRows Read(JsonElement backup);

    /// <summary>Deletes every row; their children go through the database's foreign keys.</summary>
    public abstract Task ClearAsync(ChefBotDbContext db, CancellationToken cancellationToken);
}
