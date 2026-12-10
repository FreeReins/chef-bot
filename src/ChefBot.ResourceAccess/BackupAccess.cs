using System.Data;
using System.IO.Compression;
using System.Text.Json;
using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;
using ChefBot.ResourceAccess.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ChefBot.ResourceAccess;

/// <summary>
/// Backs the database up to compressed JSON files and restores from them. The files hold
/// ChefBot's own data rather than a PostgreSQL dump, so they don't depend on database tools
/// or versions. They include password hashes: treat them as private. The message bus's own
/// tables are not included.
/// </summary>
internal sealed class BackupAccess(ChefBotDbContext db, string folder) : IBackupAccess
{
    private const string Pattern = "chefbot-backup-*.json.gz";

    /// <summary>How a backup file is created: readable only by ChefBot's own user, outside Windows.</summary>
    internal static FileStreamOptions PrivateFile
    {
        get
        {
            var options = new FileStreamOptions { Mode = FileMode.Create, Access = FileAccess.Write };
            if (!OperatingSystem.IsWindows())
            {
                options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            }

            return options;
        }
    }

    public async Task<StoredBackup> CreateAsync(string name, CancellationToken cancellationToken)
    {
        CreateFolder(folder);

        // Written under another name and renamed once complete, so a backup that fails part way (a database error,
        // a restart) never leaves a cut-off file that looks like a good one. The name doesn't match Pattern.
        var path = Path.Combine(folder, name);
        var partial = path + ".partial";
        try
        {
            // Every table is read from one snapshot of the database. Without it each query sees the data as it is
            // when that query runs, so on a large database, where the backup takes a while, changes saved meanwhile
            // land in some tables and not others: children missing their parents, or rows the restore can't insert.
            await using (var snapshot = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken))
            await using (var file = new FileStream(partial, PrivateFile))
            await using (var zip = new GZipStream(file, CompressionLevel.Optimal))
            await using (var writer = new Utf8JsonWriter(zip))
            {
                await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY", cancellationToken);
                writer.WriteStartObject();
                writer.WriteString("createdAt", DateTimeOffset.UtcNow);
                foreach (var table in BackupTables.All)
                {
                    // One table's rows in memory at a time.
                    await table.WriteAsync(db, writer, cancellationToken);
                    await writer.FlushAsync(cancellationToken);
                }

                writer.WriteEndObject();
            }

            File.Move(partial, path, overwrite: true);
        }
        catch
        {
            File.Delete(partial);
            throw;
        }

        return Describe(new FileInfo(path));
    }

    public IReadOnlyList<StoredBackup> List()
    {
        if (!Directory.Exists(folder))
        {
            return [];
        }

        return new DirectoryInfo(folder).GetFiles(Pattern).Select(Describe).ToList();
    }

    public Task<ReceivedBackup> ReceiveAsync(Stream content, CancellationToken cancellationToken) =>
        new BackupImporter(folder).ReceiveAsync(content, cancellationToken);

    public StoredBackup Keep(string temporaryName, string name, DateTimeOffset createdAt) =>
        new BackupImporter(folder).Keep(temporaryName, name, createdAt);

    public void Discard(string temporaryName) => new BackupImporter(folder).Discard(temporaryName);

    public void Delete(string name) => File.Delete(Path.Combine(folder, name));

    public Stream OpenRead(string name) => File.OpenRead(Path.Combine(folder, name));

    public async Task<BackupCounts> CountAsync(string name, CancellationToken cancellationToken)
    {
        BackupOutline outline;
        await using (var file = File.OpenRead(Path.Combine(folder, name)))
        await using (var zip = new GZipStream(file, CompressionMode.Decompress))
        {
            outline = await JsonSerializer.DeserializeAsync(zip, BackupJson.Default.BackupOutline, cancellationToken)
                ?? throw new InvalidDataException("The backup file is empty.");
        }

        return new BackupCounts(
            outline.Recipes.Count,
            outline.RecipeImageData.Count,
            outline.MealPlans.Count,
            outline.MealPlans.Sum(plan => plan.Meals.Count),
            outline.MealPlans.Sum(plan => plan.ShoppingItems.Count),
            outline.PantryItems.Count,
            outline.ManualShoppingItems.Count,
            outline.Users.Count,
            outline.GroceryStores.Count,
            outline.PlanStyles.Count);
    }

    public async Task RestoreAsync(string name, CancellationToken cancellationToken)
    {
        List<BackupRows> restored;
        await using (var file = File.OpenRead(Path.Combine(folder, name)))
        await using (var zip = new GZipStream(file, CompressionMode.Decompress))
        {
            using var backup = await JsonDocument.ParseAsync(zip, cancellationToken: cancellationToken);
            if (backup.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidDataException("The backup file is empty.");
            }

            restored = BackupTables.All.Select(table => table.Read(backup.RootElement)).ToList();
        }

        // One transaction: either everything is replaced, or nothing changes.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        foreach (var rows in restored)
        {
            await rows.BeforeRestoreAsync(db, cancellationToken);
        }

        // These aren't backed up, and point at users. Access links are made again. API tokens aren't backed up, so
        // a token revoked since the backup can't come back: like everyone signing in again, assistants need new
        // tokens after a restore.
        await db.AccessLinks.ExecuteDeleteAsync(cancellationToken);
        await db.ApiTokens.ExecuteDeleteAsync(cancellationToken);
        foreach (var table in BackupTables.All.Reverse())
        {
            await table.ClearAsync(db, cancellationToken);
        }

        db.ChangeTracker.Clear();
        foreach (var rows in restored)
        {
            rows.AddTo(db);
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        db.ChangeTracker.Clear();
    }

    /// <summary>
    /// Makes the backup folder. A backup holds every account's password hash and everything else ChefBot stores, so
    /// on Linux and macOS only ChefBot's own user can read it. On Windows the folder's permissions decide, as for the
    /// rest of Data:Root.
    /// </summary>
    internal static void CreateFolder(string folder)
    {
        if (OperatingSystem.IsWindows())
        {
            Directory.CreateDirectory(folder);
        }
        else
        {
            Directory.CreateDirectory(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    internal static StoredBackup Describe(FileInfo file) =>
        new(file.Name, new DateTimeOffset(file.LastWriteTimeUtc, TimeSpan.Zero), file.Length);
}
