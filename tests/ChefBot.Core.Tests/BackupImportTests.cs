using System.IO.Compression;
using System.Text;
using System.Text.Json;
using ChefBot.Core.Managers.Contracts;
using ChefBot.Core.ResourceAccess;
using ChefBot.Core.ResourceAccess.Contracts.Messages;

namespace ChefBot.Core.Tests;

public class BackupImportTests
{
    private const string Backup = """
        {
          "createdAt": "2026-10-05T03:00:00Z",
          "recipes": [{ "id": "01a205ad-21f4-7298-8339-6894f86b3f59", "name": "Soup", "ingredients": [], "images": [] }],
          "users": [{ "id": "01a205ac-e1f6-7b24-9270-e7a6e40d1a7f", "username": "admin", "isAdmin": true }]
        }
        """;

    private static readonly DateTimeOffset MadeAt = new(2026, 10, 5, 3, 0, 0, TimeSpan.Zero);

    [Test]
    public async Task An_imported_backup_joins_the_list_named_and_dated_when_it_was_made()
    {
        var core = new TestCore();
        core.Backups.Upload = new ReceivedBackup("upload-1.partial", MadeAt, Users: 1);

        var response = await core.MaintenanceManager().ImportBackupAsync(Stream.Null, default);

        var file = response.Files.Single();
        await Assert.That(file.Name).IsEqualTo(TestData.Notifications.BackupName(TimeZoneInfo.ConvertTime(MadeAt, core.Clock.LocalTimeZone)));
        await Assert.That(file.CreatedAt).IsEqualTo(MadeAt);
        await Assert.That(core.Backups.Waiting.Count).IsEqualTo(0);
    }

    [Test]
    public async Task A_file_that_isnt_a_backup_is_turned_away()
    {
        var core = new TestCore();

        RuleViolationException? refused = null;
        try
        {
            await core.MaintenanceManager().ImportBackupAsync(Stream.Null, default);
        }
        catch (RuleViolationException exception)
        {
            refused = exception;
        }

        await Assert.That(refused).IsNotNull();
        await Assert.That(core.Backups.Files.Count).IsEqualTo(0);
    }

    [Test]
    public async Task A_backup_with_no_accounts_or_one_already_listed_is_turned_away_and_not_kept()
    {
        var core = new TestCore();
        core.Backups.Upload = new ReceivedBackup("upload-1.partial", MadeAt, Users: 0);
        var noAccounts = await Refusal(core);

        core.Backups.Upload = new ReceivedBackup("upload-2.partial", MadeAt, Users: 1);
        await core.MaintenanceManager().ImportBackupAsync(Stream.Null, default);
        core.Backups.Upload = new ReceivedBackup("upload-3.partial", MadeAt, Users: 1);
        var twice = await Refusal(core);

        await Assert.That(noAccounts).IsTypeOf<RuleViolationException>();
        await Assert.That(twice).IsTypeOf<ConflictException>();
        await Assert.That(core.Backups.Files.Count).IsEqualTo(1);
        await Assert.That(core.Backups.Waiting.Count).IsEqualTo(0);
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task A_compressed_or_plain_upload_is_kept_compressed_and_dated_from_the_file(bool compressed)
    {
        var folder = Directory.CreateTempSubdirectory("chefbot-import-test").FullName;
        try
        {
            var access = new BackupAccess(null!, folder);
            var bytes = Encoding.UTF8.GetBytes(Backup);
            using var upload = new MemoryStream(compressed ? Gzip(bytes) : bytes);

            var received = await access.ReceiveAsync(upload, CancellationToken.None);
            var kept = access.Keep(received.TemporaryName, "chefbot-backup-20261005-030000.json.gz", received.CreatedAt!.Value);
            var counts = await access.CountAsync(kept.Name, CancellationToken.None);

            await Assert.That(received.Users).IsEqualTo(1);
            await Assert.That(received.CreatedAt).IsEqualTo(MadeAt);
            await Assert.That(kept.CreatedAt).IsEqualTo(MadeAt);
            await Assert.That(counts.Recipes).IsEqualTo(1);
            await Assert.That(string.Join(",", Directory.GetFiles(folder).Select(Path.GetFileName))).IsEqualTo(kept.Name);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Test]
    [Arguments("not json at all")]
    [Arguments("""{ "users": [{ "id": "not a guid" }] }""")]
    [Arguments("""{ "createdAt": "2026-10-05T03:00:00Z", "users": [""")]
    public async Task An_upload_that_cant_be_restored_leaves_nothing_behind(string content)
    {
        var folder = Directory.CreateTempSubdirectory("chefbot-import-test").FullName;
        try
        {
            Exception? thrown = null;
            try
            {
                using var upload = new MemoryStream(Encoding.UTF8.GetBytes(content));
                await new BackupAccess(null!, folder).ReceiveAsync(upload, CancellationToken.None);
            }
            catch (Exception exception) when (exception is InvalidDataException or JsonException)
            {
                thrown = exception;
            }

            await Assert.That(thrown).IsNotNull();
            await Assert.That(Directory.GetFiles(folder).Length).IsEqualTo(0);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static async Task<Exception?> Refusal(TestCore core)
    {
        try
        {
            await core.MaintenanceManager().ImportBackupAsync(Stream.Null, default);
            return null;
        }
        catch (ChefBotException exception)
        {
            return exception;
        }
    }

    private static byte[] Gzip(byte[] bytes)
    {
        using var output = new MemoryStream();
        using (var zip = new GZipStream(output, CompressionLevel.Fastest))
        {
            zip.Write(bytes);
        }

        return output.ToArray();
    }
}
