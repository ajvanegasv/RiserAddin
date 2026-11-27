using System.IO;
using System.Text;
using System.Text.Json;
using JetBrains.Annotations;

namespace RiserAddIn.Contracts;

/// <summary>
///     Encapsulates explicit NDJSON (Newline Delimited JSON) framing for stream communication.
/// </summary>
[PublicAPI]
public static class BridgeMessageFraming
{
    private static readonly Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    private static readonly JsonSerializerOptions DefaultJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    /// <summary>
    ///     Serializes an object to JSON and writes it followed by a newline delimiter.
    /// </summary>
    public static async Task WriteMessageAsync<T>(
        Stream stream,
        T message,
        CancellationToken cancellationToken = default)
    {
        if (stream is null)
        {
            throw new ArgumentNullException(nameof(stream));
        }

        var json = JsonSerializer.Serialize(message, DefaultJsonOptions);
        var bytes = Utf8NoBom.GetBytes(json + "\n");

#if NET8_0_OR_GREATER
        await stream.WriteAsync(bytes.AsMemory(), cancellationToken).ConfigureAwait(false);
#else
        await stream.WriteAsync(bytes, 0, bytes.Length, cancellationToken).ConfigureAwait(false);
#endif
        await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    ///     Reads a single newline-delimited line from the stream and deserializes it to type <typeparamref name="T"/>.
    /// </summary>
    public static async Task<T?> ReadMessageAsync<T>(
        Stream stream,
        CancellationToken cancellationToken = default)
    {
        if (stream is null)
        {
            throw new ArgumentNullException(nameof(stream));
        }

        var line = await ReadLineAsync(stream, cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(line))
        {
            return default;
        }

        return JsonSerializer.Deserialize<T>(line!, DefaultJsonOptions);
    }

    private static async Task<string?> ReadLineAsync(Stream stream, CancellationToken cancellationToken)
    {
        using var memoryStream = new MemoryStream();
        var buffer = new byte[1];

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
#if NET8_0_OR_GREATER
            var bytesRead = await stream.ReadAsync(buffer.AsMemory(0, 1), cancellationToken).ConfigureAwait(false);
#else
            var bytesRead = await stream.ReadAsync(buffer, 0, 1, cancellationToken).ConfigureAwait(false);
#endif
            if (bytesRead == 0)
            {
                if (memoryStream.Length == 0)
                {
                    return null;
                }

                break;
            }

            var b = buffer[0];
            if (b == (byte)'\n')
            {
                break;
            }

            if (b != (byte)'\r')
            {
                memoryStream.WriteByte(b);
            }
        }

        return Utf8NoBom.GetString(memoryStream.ToArray());
    }
}
