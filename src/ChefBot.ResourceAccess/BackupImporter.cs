using System.IO.Compression;
using System.Text.Json;
using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.ResourceAccess;

/// <summary>Backups uploaded from elsewhere: another install, or a copy downloaded and kept safe.</summary>
/// <param name="folder">The backup folder.</param>
internal sealed class BackupImporter(string folder)
{
    /// <summary>The first two bytes of every gzip file.</summary>
    private static readonly byte[] GzipMagic = [0x1f, 0x8b];

    public async Task<ReceivedBackup> ReceiveAsync(Stream content, CancellationToken cancellationToken)
    {
        BackupAccess.CreateFolder(folder);

        // In the backup folder, so keeping it is a rename on the same disk; the name doesn't match Pattern.
        var temporaryName = $"upload-{Guid.CreateVersion7():N}.partial";
        var path = Path.Combine(folder, temporaryName);
        try
        {
            // Kept compressed, like ChefBot's own backups. A plain .json, say one unpacked to look inside, is
            // compressed on the way in.
            var start = new byte[GzipMagic.Length];
            var read = await content.ReadAtLeastAsync(start, start.Length, throwOnEndOfStream: false, cancellationToken);
            await using (var file = new FileStream(path, BackupAccess.PrivateFile))
            {
                if (read == start.Length && start.AsSpan().SequenceEqual(GzipMagic))
                {
                    await file.WriteAsync(start.AsMemory(0, read), cancellationToken);
                    await content.CopyToAsync(file, cancellationToken);
                }
                else
                {
                    await using var zip = new GZipStream(file, CompressionLevel.Optimal);
                    await zip.WriteAsync(start.AsMemory(0, read), cancellationToken);
                    await content.CopyToAsync(zip, cancellationToken);
                }
            }

            return await CheckAsync(temporaryName, path, cancellationToken);
        }
        catch
        {
            File.Delete(path);
            throw;
        }
    }

    public StoredBackup Keep(string temporaryName, string name, DateTimeOffset createdAt)
    {
        var path = Path.Combine(folder, name);
        File.Move(Path.Combine(folder, temporaryName), path, overwrite: false);
        File.SetLastWriteTimeUtc(path, createdAt.UtcDateTime);
        return BackupAccess.Describe(new FileInfo(path));
    }

    public void Discard(string temporaryName) => File.Delete(Path.Combine(folder, temporaryName));

    /// <summary>Reads every table as a restore would, so a file that can't be restored is turned away now.</summary>
    private static async Task<ReceivedBackup> CheckAsync(string temporaryName, string path, CancellationToken cancellationToken)
    {
        await using var file = File.OpenRead(path);
        await using var zip = new GZipStream(file, CompressionMode.Decompress);
        using var backup = await JsonDocument.ParseAsync(zip, cancellationToken: cancellationToken);
        var root = backup.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException("The file isn't a ChefBot backup.");
        }

        foreach (var table in BackupTables.All)
        {
            table.Read(root);
        }

        DateTimeOffset? createdAt = root.TryGetProperty("createdAt", out var made) && made.TryGetDateTimeOffset(out var at) ? at : null;
        var users = root.TryGetProperty("users", out var list) && list.ValueKind == JsonValueKind.Array ? list.GetArrayLength() : 0;
        return new ReceivedBackup(temporaryName, createdAt, users);
    }
}
