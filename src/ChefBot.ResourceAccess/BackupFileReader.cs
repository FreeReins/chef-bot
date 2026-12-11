using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace ChefBot.ResourceAccess;

/// <summary>
/// Reads a backup file's JSON a row at a time, so checking or restoring a backup with hundreds of MB of photos holds
/// about one row of it in memory, never the whole file. The file is an object whose array properties are tables:
/// <see cref="NextTableAsync"/> moves to each in turn and <see cref="RowsAsync{T}"/> reads the rows of the one it
/// moved to. Anything else in the file is skipped, apart from <see cref="CreatedAt"/>.
/// </summary>
/// <param name="source">The file's JSON, already decompressed.</param>
internal sealed class BackupFileReader(Stream source)
{
    private byte[] buffer = new byte[64 * 1024];
    private int start;
    private int end;
    private bool ended;
    private JsonReaderState state;
    private bool begun;
    private bool inTable;
    private string? propertyName;
    private DateTimeOffset? date;

    /// <summary>When the backup was made, once <see cref="NextTableAsync"/> has passed it; null when the file doesn't say.</summary>
    public DateTimeOffset? CreatedAt { get; private set; }

    /// <summary>The size in bytes of the last row's JSON, to judge how much is waiting to be saved.</summary>
    public long RowBytes { get; private set; }

    /// <summary>
    /// Moves to the next table and gives its name, or null at the end of the file. Rows of the table before that
    /// weren't read are skipped. Throws <see cref="InvalidDataException"/> when the file isn't a JSON object and a
    /// <see cref="JsonException"/> when it isn't JSON or ends part way.
    /// </summary>
    public async Task<string?> NextTableAsync(CancellationToken cancellationToken)
    {
        if (!begun)
        {
            var first = await NextTokenAsync(cancellationToken);
            if (first != JsonTokenType.StartObject)
            {
                throw new InvalidDataException("The file isn't a ChefBot backup.");
            }

            begun = true;
        }

        if (inTable)
        {
            await SkipAsync(cancellationToken);
            inTable = false;
        }

        while (await NextTokenAsync(cancellationToken) == JsonTokenType.PropertyName)
        {
            var name = propertyName!;
            var value = await NextTokenAsync(cancellationToken);
            if (value == JsonTokenType.StartArray)
            {
                inTable = true;
                return name;
            }

            if (name == "createdAt" && value == JsonTokenType.String)
            {
                CreatedAt = date;
            }
            else if (value == JsonTokenType.StartObject)
            {
                await SkipAsync(cancellationToken);
            }
        }

        return null; // the end of the root object; anything after it isn't read
    }

    /// <summary>The rows of the table <see cref="NextTableAsync"/> moved to, read one at a time; nulls are left out.</summary>
    public async IAsyncEnumerable<T> RowsAsync<T>(JsonTypeInfo<T> row, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        while (inTable)
        {
            if (!TryReadRow(row, out var value))
            {
                await FillAsync(cancellationToken);
            }
            else if (value is not null)
            {
                yield return value;
            }
        }
    }

    /// <summary>Reads one row, or the end of the table; false when the buffer doesn't hold all of it yet.</summary>
    private bool TryReadRow<T>(JsonTypeInfo<T> row, out T? value)
    {
        value = default;
        var reader = new Utf8JsonReader(buffer.AsSpan(start, end - start), ended, state);
        if (!reader.Read())
        {
            return false;
        }

        if (reader.TokenType == JsonTokenType.EndArray)
        {
            inTable = false;
            Consume(ref reader);
            return true;
        }

        // The serializer needs the whole row in front of it: check on a copy before reading.
        var whole = reader;
        if (!whole.TrySkip())
        {
            return false;
        }

        var from = reader.TokenStartIndex;
        value = JsonSerializer.Deserialize(ref reader, row);
        RowBytes = reader.BytesConsumed - from;
        Consume(ref reader);
        return true;
    }

    private async Task<JsonTokenType> NextTokenAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            if (TryReadToken(out var token))
            {
                return token;
            }

            await FillAsync(cancellationToken);
        }
    }

    private bool TryReadToken(out JsonTokenType token)
    {
        var reader = new Utf8JsonReader(buffer.AsSpan(start, end - start), ended, state);
        if (!reader.Read())
        {
            token = default;
            return false;
        }

        token = reader.TokenType;
        propertyName = token == JsonTokenType.PropertyName ? reader.GetString() : null;
        date = token == JsonTokenType.String && reader.TryGetDateTimeOffset(out var at) ? at : null;
        Consume(ref reader);
        return true;
    }

    /// <summary>Skips to the end of the object or array just opened, token by token, whatever its size.</summary>
    private async Task SkipAsync(CancellationToken cancellationToken)
    {
        var depth = 1;
        while (depth > 0)
        {
            var token = await NextTokenAsync(cancellationToken);
            if (token is JsonTokenType.StartObject or JsonTokenType.StartArray)
            {
                depth++;
            }
            else if (token is JsonTokenType.EndObject or JsonTokenType.EndArray)
            {
                depth--;
            }
        }
    }

    private void Consume(ref Utf8JsonReader reader)
    {
        start += (int)reader.BytesConsumed;
        state = reader.CurrentState;
    }

    /// <summary>
    /// Reads on from the file, filling the buffer. The buffer grows only when one row doesn't fit in it, so it ends
    /// up about the size of the largest photo.
    /// </summary>
    private async Task FillAsync(CancellationToken cancellationToken)
    {
        if (ended)
        {
            throw new JsonException(begun ? "The backup file ends part way through." : "The backup file is empty.");
        }

        if (start > 0)
        {
            buffer.AsSpan(start, end - start).CopyTo(buffer);
            end -= start;
            start = 0;
        }
        else if (end == buffer.Length)
        {
            Array.Resize(ref buffer, buffer.Length * 2);
        }

        while (end < buffer.Length)
        {
            var read = await source.ReadAsync(buffer.AsMemory(end), cancellationToken);
            if (read == 0)
            {
                ended = true;
                return;
            }

            end += read;
        }
    }
}
