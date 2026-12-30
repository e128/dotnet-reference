using System;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Architecture.Tests;

/// <summary>
///     Reads the evaluated <c lang="xml">ProjectReference</c> items of a project through <c lang="bash">dotnet msbuild -getItem</c>.
///     Evaluation runs the imported props and targets and does not build or restore.
/// </summary>
internal static class EvaluatedProjectGraph
{
    private static readonly TimeSpan EvaluationTimeout = TimeSpan.FromMinutes(2);

    public static async Task<string> EvaluateProjectReferencesAsync(string projectFile, CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = "dotnet",
            WorkingDirectory = Path.GetDirectoryName(projectFile),
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            ArgumentList = { "msbuild", projectFile, "-nologo", "-getItem:ProjectReference" }
        };

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(EvaluationTimeout);
        var result = await Process.RunAndCaptureTextAsync(startInfo, timeout.Token);
        if (result.ExitStatus.ExitCode is not 0)
        {
            throw new InvalidOperationException(
                $"dotnet msbuild failed for '{projectFile}' (exit {result.ExitStatus.ExitCode.ToString(CultureInfo.InvariantCulture)}): {result.StandardOutput}{result.StandardError}");
        }

        return result.StandardOutput;
    }

    public static ImmutableArray<string> CompileReferences(string getItemJson)
    {
        using var document = JsonDocument.Parse(getItemJson);
        if (!document.RootElement.TryGetProperty("Items", out var items)
            || !items.TryGetProperty("ProjectReference", out var references))
        {
            return [];
        }

        return
        [
            .. references.EnumerateArray()
                .Where(static item => !IsAnalyzerOnly(item))
                .Select(static item => Stem(item.GetProperty("Identity").GetString() ?? string.Empty))
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)
        ];
    }

    private static bool IsAnalyzerOnly(JsonElement item)
    {
        return Metadata(item, "OutputItemType").Equals("Analyzer", StringComparison.OrdinalIgnoreCase)
            || Metadata(item, "ReferenceOutputAssembly").Equals("false", StringComparison.OrdinalIgnoreCase);
    }

    private static string Metadata(JsonElement item, string name)
    {
        return item.TryGetProperty(name, out var value) ? value.GetString() ?? string.Empty : string.Empty;
    }

    private static string Stem(string include)
    {
        return Path.GetFileNameWithoutExtension(include.Replace('\\', '/').Split('/')[^1]);
    }
}
