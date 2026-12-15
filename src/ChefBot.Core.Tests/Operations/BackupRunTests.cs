using ChefBot.Contracts.Messages;

namespace ChefBot.Core.Tests.Operations;

public class BackupRunTests
{
    [Test]
    public async Task Back_up_now_only_queues_the_backup()
    {
        var core = new TestCore();

        await core.MaintenanceManager().RunBackupAsync(default);

        await Assert.That(core.Backups.Files.Count).IsEqualTo(0);
        await Assert.That(core.Messages.Published.OfType<RunBackup>().Single().RequestedAt).IsEqualTo(core.Clock.Now);
    }

    [Test]
    public async Task The_queued_backup_is_made_once_and_announced()
    {
        var core = new TestCore();
        var command = new RunBackup(core.Clock.Now);

        var made = await core.MaintenanceManager().BackUpNowAsync(command, default);
        var again = await core.MaintenanceManager().BackUpNowAsync(command, default);

        await Assert.That(made).IsNotNull();
        await Assert.That(again).IsNull();
        await Assert.That(core.Backups.Files.Count).IsEqualTo(1);
        await Assert.That(core.Messages.Published.OfType<BackupFinished>().Single().Succeeded).IsTrue();
        await Assert.That(core.Settings.Backups.LastResult!).StartsWith("Backed up on");
    }

    [Test]
    public async Task A_backup_asked_for_after_the_last_one_is_still_made()
    {
        var core = new TestCore();
        await core.MaintenanceManager().BackUpNowAsync(new RunBackup(core.Clock.Now), default);
        core.Clock.Now = core.Clock.Now.AddMinutes(5);

        await core.MaintenanceManager().BackUpNowAsync(new RunBackup(core.Clock.Now), default);

        await Assert.That(core.Backups.Files.Count).IsEqualTo(2);
    }

    [Test]
    public async Task A_second_press_waits_for_the_running_backup_and_is_covered_by_it()
    {
        var core = new TestCore();
        var writing = new TaskCompletionSource();
        core.Backups.Writing = writing;

        var first = core.MaintenanceManager().BackUpNowAsync(new RunBackup(core.Clock.Now), default);
        var second = core.MaintenanceManager().BackUpNowAsync(new RunBackup(core.Clock.Now), default);
        var scheduled = core.MaintenanceManager().RunDueBackupAsync(new RunDueBackup(null), default);
        var waiting = second.IsCompleted || scheduled.IsCompleted;
        writing.SetResult();

        await Assert.That(waiting).IsFalse();
        await Assert.That(await first).IsNotNull();
        await Assert.That(await second).IsNull();
        await scheduled;
        await Assert.That(core.Backups.Overlaps).IsEqualTo(0);
    }

    [Test]
    public async Task A_backup_the_database_fails_is_recorded_and_announced_then_left_to_retry()
    {
        var core = new TestCore();
        core.Settings.Backups.LastResult = "Backed up on 2026-11-07 03:00. Removed 0 old backups.";
        core.Backups.Failure = new InvalidOperationException("The database connection was lost.");

        Exception? thrown = null;
        try
        {
            await core.MaintenanceManager().BackUpNowAsync(new RunBackup(core.Clock.Now), default);
        }
        catch (InvalidOperationException exception)
        {
            thrown = exception;
        }

        await Assert.That(thrown).IsNotNull();
        await Assert.That(core.Settings.Backups.LastResult!).Contains("failed: The database connection was lost.");
        await Assert.That(core.Messages.Published.OfType<BackupFinished>().Single().Succeeded).IsFalse();
    }
}
