using System.IO;

namespace Corpus;

internal static class Disposal
{
    internal static long Write()
    {
        var stream = new MemoryStream();
        stream.WriteByte(1);
        return stream.Length;
    }
}
