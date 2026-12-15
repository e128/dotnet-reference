using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace PerfGate;

internal sealed class BaselineFile
{
    internal const int CurrentSchema = 1;

    internal int Schema { get; init; } = CurrentSchema;

    internal string Runtime { get; init; } = string.Empty;

    internal string RecordedAt { get; init; } = string.Empty;

    internal string Commit { get; init; } = string.Empty;

    internal string Job { get; init; } = string.Empty;

    internal IReadOnlyList<BenchmarkResult> Results { get; init; } = [];

    internal static async Task<BaselineFile> LoadAsync(string path)
    {
        string json;
        try
        {
            json = await File.ReadAllTextAsync(path, CancellationToken.None).ConfigureAwait(false);
        }
        catch (FileNotFoundException exception)
        {
            throw new FileNotFoundException($"Baseline not found: {path}", path, exception);
        }

        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var schema = root.TryGetProperty("schema", out var schemaElement) && schemaElement.TryGetInt32(out var value)
            ? value
            : 0;
        if (schema != CurrentSchema)
        {
            throw new InvalidDataException(string.Create(
                CultureInfo.InvariantCulture,
                $"Unsupported baseline schema {schema} in {path}"));
        }

        return new BaselineFile
        {
            Schema = schema,
            Runtime = ReadString(root, "runtime"),
            RecordedAt = ReadString(root, "recordedAt"),
            Commit = ReadString(root, "commit"),
            Job = ReadString(root, "job"),
            Results = ReadResults(root),
        };
    }

    internal async Task SaveAsync(string path)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            _ = Directory.CreateDirectory(directory);
        }

        await using var buffer = new MemoryStream();
        await using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteNumber("schema", Schema);
            writer.WriteString("runtime", Runtime);
            writer.WriteString("recordedAt", RecordedAt);
            writer.WriteString("commit", Commit);
            writer.WriteString("job", Job);
            writer.WriteStartArray("results");
            foreach (var result in Results)
            {
                writer.WriteStartObject();
                writer.WriteString("name", result.Name);
                writer.WriteNumber("meanNs", result.MeanNs);
                writer.WriteNumber("standardDeviationNs", result.StandardDeviationNs);
                writer.WriteNumber("standardErrorNs", result.StandardErrorNs);
                writer.WriteNumber("n", result.N);
                writer.WriteNumber("allocatedBytes", result.AllocatedByteSize);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        var text = Encoding.UTF8.GetString(buffer.ToArray()) + "\n";
        await File.WriteAllTextAsync(path, text, CancellationToken.None).ConfigureAwait(false);
    }

    private static List<BenchmarkResult> ReadResults(JsonElement root)
    {
        var results = new List<BenchmarkResult>();
        if (!root.TryGetProperty("results", out var resultsElement) || resultsElement.ValueKind is not JsonValueKind.Array)
        {
            return results;
        }

        foreach (var item in resultsElement.EnumerateArray())
        {
            var name = ReadString(item, "name");
            if (name.Length is 0)
            {
                continue;
            }

            results.Add(new BenchmarkResult(
                name,
                ReadNumber(item, "meanNs"),
                ReadNumber(item, "standardDeviationNs"),
                ReadNumber(item, "standardErrorNs"),
                ReadInt(item, "n"),
                ReadNumber(item, "allocatedBytes")));
        }

        return results;
    }

    private static string ReadString(JsonElement element, string property)
    {
        return element.TryGetProperty(property, out var value) && value.ValueKind is JsonValueKind.String
            ? value.GetString() ?? string.Empty
            : string.Empty;
    }

    private static double ReadNumber(JsonElement element, string property)
    {
        return element.TryGetProperty(property, out var value) && value.TryGetDouble(out var number) ? number : 0;
    }

    private static int ReadInt(JsonElement element, string property)
    {
        return element.TryGetProperty(property, out var value) && value.TryGetInt32(out var number) ? number : 0;
    }
}
