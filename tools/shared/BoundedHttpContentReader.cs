using System;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace E128.Tools;

internal static class BoundedHttpContentReader
{
    private const int ChunkLength = 81920;

    internal static async Task<byte[]> ReadAsync(HttpContent content, long maxLength, CancellationToken cancellationToken)
    {
        if (content.Headers.ContentLength is { } length && length > maxLength)
        {
            throw Exceeds(maxLength);
        }

        await using var stream = await content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        return await ReadAsync(stream, maxLength, cancellationToken).ConfigureAwait(false);
    }

    internal static async Task<byte[]> ReadAsync(Stream source, long maxLength, CancellationToken cancellationToken)
    {
        await using var destination = new MemoryStream();
        var buffer = new byte[ChunkLength];
        long total = 0;
        var read = await source.ReadAsync(buffer.AsMemory(), cancellationToken).ConfigureAwait(false);
        while (read is > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            total += read;
            if (total > maxLength)
            {
                throw Exceeds(maxLength);
            }

            await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
            read = await source.ReadAsync(buffer.AsMemory(), cancellationToken).ConfigureAwait(false);
        }

        return destination.ToArray();
    }

    private static InvalidOperationException Exceeds(long maxLength)
    {
        return new InvalidOperationException(
            string.Create(
                CultureInfo.InvariantCulture,
                $"Response content exceeds the {maxLength}-byte limit."));
    }
}
