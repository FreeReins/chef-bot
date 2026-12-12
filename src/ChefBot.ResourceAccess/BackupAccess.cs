using System.Collections.Concurrent;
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

    /// <summary>One per backup folder, so backups made in this process never overlap.</summary>
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> Gates = new(StringComparer.Ordinal);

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

    public async Task<IDisposable> HoldAsync(CancellationToken cancellationToken)
    {
        var gate = Gates.GetOrAdd(Path.GetFullPath(folder), _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken);
        return new Hold(gate);
    }

    public async Task<StoredBackup> CreateAsync(string name, CancellationToken cancellationToken)
    {
        CreateFolder(folder);
        RemoveLeftovers();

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
                    // One row in memory at a time, so the photos never are all at once.
                    await table.WriteAsync(db, writer, cancellationToken);
                }

                writer.WriteEndObject();
                await writer.FlushAsync(cancellationToken);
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
        // One transaction: either everything is replaced, or nothing changes, even when the file turns out to be
        // damaged part way through. The rows are read and inserted a batch at a time, so a backup with hundreds of
        // MB of photos is never in memory all at once.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var tables = new Dictionary<string, BackupRows>();
        foreach (var table in BackupTables.All)
        {
            tables[table.Name] = await table.StartRestoreAsync(db, cancellationToken);
        }

        // These aren't backed up, and point at users. Access links are made again. API tokens aren't backed up, so
        // a token revoked since the backup can't come back: like everyone signing in again, assistants need new
        // tokens after a restore.
        await db.AccessLinks.ExecuteDeleteAsync(cancellationToken);
        await db.ApiTokens.ExecuteDeleteAsync(cancellationToken);

        // Nor are the recipes the feeds staged: the next check of each restored feed finds them again.
        await db.StagedRecipes.ExecuteDeleteAsync(cancellationToken);
        foreach (var table in BackupTables.All.Reverse())
        {
            await table.ClearAsync(db, cancellationToken);
        }

        db.ChangeTracker.Clear();

        // In the file's order, as long as the tables a table points at are already in. ChefBot writes them in that
        // order, so its own backups take one pass; a file whose tables were reordered, say by a tool that sorts JSON
        // keys, is read again for the tables that had to wait.
        var dependencies = BackupTables.Dependencies(db.Model);
        var firstPass = true;
        while (tables.Count > 0)
        {
            var inserted = await InsertReadyTablesAsync(name, tables, dependencies, firstPass, cancellationToken);
            if (!inserted && !firstPass)
            {
                throw new InvalidDataException("The backup's tables point at each other in a loop.");
            }
            firstPass = false;
        }

        await transaction.CommitAsync(cancellationToken);
        db.ChangeTracker.Clear();
    }

    /// <summary>
    /// Reads the backup file once, inserting each table still to come whose tables it points at are in, and removes
    /// it from <paramref name="tables"/>. After the first pass a table the file doesn't hold is removed too, as there
    /// is nothing to wait for. Says whether any table was inserted.
    /// </summary>
    private async Task<bool> InsertReadyTablesAsync(
        string name,
        Dictionary<string, BackupRows> tables,
        IReadOnlyDictionary<string, IReadOnlySet<string>> dependencies,
        bool firstPass,
        CancellationToken cancellationToken)
    {
        await using var file = File.OpenRead(Path.Combine(folder, name));
        await using var zip = new GZipStream(file, CompressionMode.Decompress);
        var reader = new BackupFileReader(zip);
        var inFile = new HashSet<string>();
        var inserted = false;
        while (await reader.NextTableAsync(cancellationToken) is { } tableName)
        {
            inFile.Add(tableName);
            if (tables.TryGetValue(tableName, out var rows) && !dependencies[tableName].Any(tables.ContainsKey))
            {
                await rows.InsertAsync(reader, db, cancellationToken);
                tables.Remove(tableName);
                inserted = true;
            }
        }

        if (firstPass)
        {
            foreach (var missing in tables.Keys.Where(table => !inFile.Contains(table)).ToList())
            {
                tables.Remove(missing);
            }
        }

        return inserted;
    }

    /// <summary>
    /// Deletes the files a backup was being written to when ChefBot stopped part way: they would otherwise stay
    /// forever. Only while holding the backup folder, so none of them is still being written. Uploads cut off the same
    /// way aren't touched: they aren't made under the hold, so one may still be arriving.
    /// </summary>
    private void RemoveLeftovers()
    {
        foreach (var leftover in new DirectoryInfo(folder).GetFiles("chefbot-backup-*.partial"))
        {
            leftover.Delete();
        }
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

    /// <summary>The backup folder held by one backup, until disposed.</summary>
    private sealed class Hold(SemaphoreSlim gate) : IDisposable
    {
        private int released;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref released, 1) == 0)
            {
                gate.Release();
            }
        }
    }
}
