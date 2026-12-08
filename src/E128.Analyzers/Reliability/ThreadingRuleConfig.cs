using System;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     Reads the list files that the E128312, E128316, and E128317 rules accept through
///     <c lang="csharp">AdditionalFiles</c>. A list file is named <c lang="csharp">vs-threading.Topic.txt</c>
///     or <c lang="csharp">vs-threading.Topic.Suffix.txt</c>. A line reads
///     <c lang="csharp">[Namespace.TypeName]::MethodName</c>, and a line that starts with a hash is a comment.
/// </summary>
internal sealed class ThreadingRuleConfig
{
    internal const string MainThreadAssertingMethods = "MainThreadAssertingMethods";

    internal const string SyncMethodsToExclude = "SyncMethodsToExcludeFromVSTHRD103";

    private const string FilePrefix = "vs-threading.";

    private const string FileExtension = ".txt";

    private const string EntrySeparator = "]::";

    private const int MinSeparatorIndex = 2;

    private readonly ImmutableArray<Entry> _entries;

    private ThreadingRuleConfig(ImmutableArray<Entry> entries)
    {
        _entries = entries;
    }

    internal static ThreadingRuleConfig Read(
        AnalyzerOptions options,
        string topic,
        CancellationToken cancellationToken)
    {
        var builder = ImmutableArray.CreateBuilder<Entry>();
        foreach (var file in options.AdditionalFiles)
        {
            if (!IsTopicFile(file.Path, topic) || file.GetText(cancellationToken) is not { } text)
            {
                continue;
            }

            var fileEntries = ImmutableArray.CreateBuilder<Entry>();
            var exact = false;
            foreach (var line in text.Lines)
            {
                if (!TryParse(line.ToString(), out var entry))
                {
                    continue;
                }

                exact |= entry.TypeName.IndexOf('`') >= 0;
                fileEntries.Add(entry);
            }

            foreach (var entry in fileEntries)
            {
                builder.Add(new Entry(entry.TypeName, entry.MethodName, exact));
            }
        }

        return new ThreadingRuleConfig(builder.ToImmutable());
    }

    internal bool Contains(ITypeSymbol? type, string methodName)
    {
        if (type is not INamedTypeSymbol named)
        {
            return false;
        }

        foreach (var entry in _entries)
        {
            if (string.Equals(entry.MethodName, methodName, StringComparison.Ordinal) && entry.Matches(named))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsTopicFile(string path, string topic)
    {
        var name = Path.GetFileName(path);
        if (!name.EndsWith(FileExtension, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var stem = name.Substring(0, name.Length - FileExtension.Length);
        var topicName = FilePrefix + topic;
        return string.Equals(stem, topicName, StringComparison.OrdinalIgnoreCase)
               || stem.StartsWith(topicName + ".", StringComparison.OrdinalIgnoreCase);
    }

    private static bool TryParse(string rawLine, [NotNullWhen(true)] out Entry? entry)
    {
        entry = null;
        var line = rawLine.Trim();
        if (line.Length is 0 || line[0] is not '[')
        {
            return false;
        }

        var separator = line.IndexOf(EntrySeparator, StringComparison.Ordinal);
        if (separator < MinSeparatorIndex)
        {
            return false;
        }

        var typeName = line.Substring(1, separator - 1).Trim();
        var methodName = line.Substring(separator + EntrySeparator.Length).Trim();
        if (typeName.Length is 0 || methodName.Length is 0)
        {
            return false;
        }

        entry = new Entry(typeName, methodName, false);
        return true;
    }

    private sealed class Entry
    {
        internal Entry(string typeName, string methodName, bool exact)
        {
            TypeName = typeName;
            MethodName = methodName;
            Exact = exact;
        }

        internal string TypeName { get; }

        internal string MethodName { get; }

        internal bool Exact { get; }

        internal bool Matches(INamedTypeSymbol type)
        {
            var lastDot = TypeName.LastIndexOf('.');
            var namespaceName = lastDot < 0 ? string.Empty : TypeName.Substring(0, lastDot);
            var simpleName = TypeName.Substring(lastDot + 1);

            var sameNamespace = namespaceName.Length is 0
                ? type.ContainingNamespace is { IsGlobalNamespace: true }
                : Namespaces.Equals(type.ContainingNamespace, namespaceName);
            if (!sameNamespace)
            {
                return false;
            }

            if (Exact)
            {
                return string.Equals(type.MetadataName, simpleName, StringComparison.Ordinal);
            }

            var tick = simpleName.IndexOf('`');
            var withoutArity = tick < 0 ? simpleName : simpleName.Substring(0, tick);
            return string.Equals(type.Name, withoutArity, StringComparison.Ordinal);
        }
    }
}
