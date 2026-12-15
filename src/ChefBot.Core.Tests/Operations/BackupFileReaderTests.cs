using System.IO.Compression;
using System.Text;
using System.Text.Json;
using ChefBot.ResourceAccess;

namespace ChefBot.Core.Tests.Operations;

public class BackupFileReaderTests
{
    private static readonly DateTimeOffset MadeAt = new(2026, 10, 5, 3, 0, 0, TimeSpan.Zero);

    private static Stream Gzipped(string json)
    {
        var packed = new MemoryStream();
        using (var zip = new GZipStream(packed, CompressionLevel.Fastest, leaveOpen: true))
        {
            zip.Write(Encoding.UTF8.GetBytes(json));
        }

        packed.Position = 0;
        return new GZipStream(packed, CompressionMode.Decompress);
    }

    [Test]
    public async Task Rows_bigger_than_the_buffer_are_read_whole_and_the_rest_is_skipped()
    {
        var photo = new byte[300_000];
        Random.Shared.NextBytes(photo);
        var id = Guid.NewGuid();
        var json = $$"""
            {
              "future": { "rows": [1, { "nested": [] }], "note": "skipped" },
              "createdAt": "2026-10-05T03:00:00Z",
              "recipeImageData": [{ "imageId": "{{id}}", "data": "{{Convert.ToBase64String(photo)}}" }, null],
              "users": [{}, {}],
              "pantryItems": []
            }
            """;
        var reader = new BackupFileReader(Gzipped(json));

        var first = await reader.NextTableAsync(default);
        var photos = new List<byte[]>();
        await foreach (var row in reader.RowsAsync(BackupJson.Default.RecipeImageDataEntity, default))
        {
            photos.Add(row.Data);
        }

        var second = await reader.NextTableAsync(default); // its rows aren't read: skipped by the next call
        var third = await reader.NextTableAsync(default);
        var end = await reader.NextTableAsync(default);

        await Assert.That(first).IsEqualTo("recipeImageData");
        await Assert.That(photos.Count).IsEqualTo(1);
        await Assert.That(photos[0].AsSpan().SequenceEqual(photo)).IsTrue();
        await Assert.That(second).IsEqualTo("users");
        await Assert.That(third).IsEqualTo("pantryItems");
        await Assert.That(end).IsNull();
        await Assert.That(reader.CreatedAt).IsEqualTo(MadeAt);
    }

    [Test]
    [Arguments("")]
    [Arguments("""{ "users": [{}, {""")]
    [Arguments("""{ "users": [{ "id": "not a guid" }] }""")]
    public async Task A_file_cut_off_or_damaged_is_turned_away(string json)
    {
        Exception? thrown = null;
        try
        {
            var reader = new BackupFileReader(Gzipped(json));
            while (await reader.NextTableAsync(default) is not null)
            {
                await foreach (var _ in reader.RowsAsync(BackupJson.Default.UserEntity, default))
                {
                }
            }
        }
        catch (Exception exception) when (exception is InvalidDataException or JsonException)
        {
            thrown = exception;
        }

        await Assert.That(thrown).IsNotNull();
    }
}
