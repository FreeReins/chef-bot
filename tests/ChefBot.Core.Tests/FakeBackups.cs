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
}
