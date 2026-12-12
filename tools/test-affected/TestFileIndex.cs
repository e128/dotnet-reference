using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace TestAffected;

internal sealed partial class TestFileIndex
{
    private readonly ImmutableArray<TestFile> _files;

    private TestFileIndex(ImmutableArray<TestFile> files)
    {
        _files = files;
    }

    internal static async Task<TestFileIndex> LoadAsync(string root, string testsRoot)
    {
        if (!Directory.Exists(testsRoot))
        {
            return new TestFileIndex([]);
        }

        var files = await Task.Run(
            () => Directory.EnumerateFiles(testsRoot, "*.cs", SearchOption.AllDirectories).ToArray(),
            CancellationToken.None).ConfigureAwait(false);

        var builder = ImmutableArray.CreateBuilder<TestFile>();
        foreach (var file in files)
        {
            var text = await File.ReadAllTextAsync(file, CancellationToken.None).ConfigureAwait(false);
            var classes = ImmutableArray.CreateBuilder<string>();
            foreach (Match match in ClassNameRegex.Matches(text))
            {
                classes.Add(match.Groups["name"].Value);
            }

            if (classes.Count is not 0)
            {
                builder.Add(new TestFile(Path.GetRelativePath(root, file), classes.ToImmutable()));
            }
        }

        return new TestFileIndex(builder.ToImmutable());
    }

    internal static TestFileIndex FromFiles(ImmutableArray<TestFile> files) => new(files);

    internal TestFile? FindByPath(string path)
    {
        var normalized = path.Replace('\\', '/');
        foreach (var file in _files)
        {
            if (string.Equals(file.Path, normalized, StringComparison.Ordinal))
            {
                return file;
            }
        }

        return null;
    }

    internal ImmutableArray<string> FindByStems(ImmutableArray<string> stems)
    {
        if (stems.IsEmpty)
        {
            return [];
        }

        var pattern = string.Join('|', stems.Select(Regex.Escape));
        var matcher = new Regex(pattern, RegexOptions.None, TimeSpan.FromSeconds(1));
        var classes = ImmutableHashSet.CreateBuilder<string>(StringComparer.Ordinal);
        foreach (var file in _files)
        {
            if (matcher.IsMatch(file.Name))
            {
                classes.UnionWith(file.Classes);
            }
        }

        return [.. classes.ToImmutable()];
    }

    [GeneratedRegex(@"\bclass\s+(?<name>[A-Za-z_][A-Za-z0-9_]*Tests)\b", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ClassNameRegex { get; }
}
