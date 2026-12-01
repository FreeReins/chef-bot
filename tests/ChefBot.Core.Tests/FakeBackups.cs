using ChefBot.Core.ResourceAccess.Contracts.Messages;
using ChefBot.Core.ResourceAccess.Contracts.Services;

namespace ChefBot.Core.Tests;

/// <summary>Backup files kept in a list, stamped with the test clock, or a failure to write one.</summary>
internal sealed class FakeBackups(TimeProvider clock) : IBackupAccess
{
    public List<StoredBackup> Files { get; } = [];

    /// <summary>Thrown by the next backup instead of writing one.</summary>
    public Exception? Failure { get; set; }

    public Task<StoredBackup> CreateAsync(string name, CancellationToken cancellationToken)
    {
        if (Failure is { } failure)
        {
            throw failure;
        }

        var file = new StoredBackup(name, clock.GetUtcNow(), 100);
        Files.Add(file);
        return Task.FromResult(file);
    }

    public IReadOnlyList<StoredBackup> List() => Files.ToList();

    public void Delete(string name) => Files.RemoveAll(file => file.Name == name);

    public Stream OpenRead(string name) => throw new NotSupportedException();

    public Task<BackupCounts> CountAsync(string name, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task RestoreAsync(string name, CancellationToken cancellationToken) => throw new NotSupportedException();

    /// <summary>What the next upload holds, or null when it isn't a backup.</summary>
    public ReceivedBackup? Upload { get; set; }

    /// <summary>Uploads received and neither kept nor discarded yet.</summary>
    public List<string> Waiting { get; } = [];

    public Task<ReceivedBackup> ReceiveAsync(Stream content, CancellationToken cancellationToken)
    {
        var upload = Upload ?? throw new InvalidDataException("The file isn't a ChefBot backup.");
        Waiting.Add(upload.TemporaryName);
        return Task.FromResult(upload);
    }

    public StoredBackup Keep(string temporaryName, string name, DateTimeOffset createdAt)
    {
        Waiting.Remove(temporaryName);
        var file = new StoredBackup(name, createdAt, 100);
        Files.Add(file);
        return file;
    }

    public void Discard(string temporaryName) => Waiting.Remove(temporaryName);
}
