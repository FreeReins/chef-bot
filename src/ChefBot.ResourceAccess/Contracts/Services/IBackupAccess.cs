using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.ResourceAccess.Contracts.Services;

/// <summary>Backup files: everything in the database as compressed JSON, kept in the backup folder.</summary>
public interface IBackupAccess
{
    /// <summary>
    /// Waits until no other backup is being made, then keeps the next one waiting until the result is disposed. Hold
    /// it from before checking whether a backup is needed until the retention rules are applied.
    /// </summary>
    Task<IDisposable> HoldAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Writes everything in the database to a new backup file, one row in memory at a time. Call it while holding
    /// <see cref="HoldAsync"/>: it deletes what backups cut off by a restart left behind.
    /// </summary>
    Task<StoredBackup> CreateAsync(string name, CancellationToken cancellationToken);

    /// <summary>Every backup file, in any order.</summary>
    IReadOnlyList<StoredBackup> List();

    void Delete(string name);

    /// <summary>Opens a backup for download.</summary>
    Stream OpenRead(string name);

    /// <summary>Counts what a backup file holds without loading it into the database.</summary>
    Task<BackupCounts> CountAsync(string name, CancellationToken cancellationToken);

    /// <summary>
    /// Replaces everything in the database with the contents of a backup, in its own transaction, reading the file a
    /// batch of rows at a time. Throws <see cref="InvalidDataException"/> or a <see cref="System.Text.Json.JsonException"/>,
    /// changing nothing, when the file can't be read.
    /// </summary>
    Task RestoreAsync(string name, CancellationToken cancellationToken);

    /// <summary>
    /// Saves an uploaded backup, compressed or plain JSON, under a temporary name, and checks that every table in it
    /// can be read back as a restore would. Throws <see cref="InvalidDataException"/> or a
    /// <see cref="System.Text.Json.JsonException"/>, keeping nothing, when it can't.
    /// </summary>
    Task<ReceivedBackup> ReceiveAsync(Stream content, CancellationToken cancellationToken);

    /// <summary>
    /// Lists a received backup under <paramref name="name"/>, dated <paramref name="createdAt"/> so the retention
    /// rules and the list treat it by when it was made. Throws <see cref="IOException"/> when that name is taken.
    /// </summary>
    StoredBackup Keep(string temporaryName, string name, DateTimeOffset createdAt);

    /// <summary>Deletes a received backup that wasn't kept; nothing happens when it is gone already.</summary>
    void Discard(string temporaryName);
}
