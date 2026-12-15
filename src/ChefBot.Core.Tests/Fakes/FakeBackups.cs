using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;

namespace ChefBot.Core.Tests.Fakes;

/// <summary>Backup files kept in a list, stamped with the test clock, or a failure to write one.</summary>
internal sealed class FakeBackups(TimeProvider clock) : IBackupAccess
{
    private readonly SemaphoreSlim gate = new(1, 1);

    public List<StoredBackup> Files { get; } = [];

    /// <summary>Backups written while another was being written: always 0 when they never overlap.</summary>
    public int Overlaps => overlaps;

    private int overlaps;

    /// <summary>Held up until set, to keep a backup running; done at once when null.</summary>
    public TaskCompletionSource? Writing { get; set; }

    private int running;

    public async Task<IDisposable> HoldAsync(CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken);
        return new Released(gate);
    }

    /// <summary>Thrown by the next backup instead of writing one.</summary>
    public Exception? Failure { get; set; }

    public async Task<StoredBackup> CreateAsync(string name, CancellationToken cancellationToken)
    {
        if (Failure is { } failure)
        {
            throw failure;
        }

        if (Interlocked.Increment(ref running) > 1)
        {
            Interlocked.Increment(ref overlaps);
        }

        try
        {
            if (Writing is { } writing)
            {
                await writing.Task;
            }

            var file = new StoredBackup(name, clock.GetUtcNow(), 100);
            Files.Add(file);
            return file;
        }
        finally
        {
            Interlocked.Decrement(ref running);
        }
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

    private sealed class Released(SemaphoreSlim gate) : IDisposable
    {
        public void Dispose() => gate.Release();
    }
}
