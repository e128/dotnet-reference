using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;

namespace TestAffected;

internal sealed class MappingResult
{
    internal MappingResult(ImmutableArray<string> classes, ImmutableArray<string> unmapped, bool fallback)
    {
        Classes = classes;
        Unmapped = unmapped;
        Fallback = fallback;
    }

    internal ImmutableArray<string> Classes { get; }

    internal ImmutableArray<string> Unmapped { get; }

    internal bool Fallback { get; }

    internal string ToJson()
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteStartArray("classes");
            foreach (var name in Classes)
            {
                writer.WriteStringValue(name);
            }

            writer.WriteEndArray();
            writer.WriteStartArray("unmapped");
            foreach (var path in Unmapped)
            {
                writer.WriteStringValue(path);
            }

            writer.WriteEndArray();
            writer.WriteBoolean("fallback", Fallback);
            writer.WriteNumber("class_count", Classes.Length);
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    internal string Describe() =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"{Classes.Length} class(es), {Unmapped.Length} unmapped, fallback={Fallback}");
}
