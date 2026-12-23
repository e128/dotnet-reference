using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace Architecture.Tests;

/// <summary>
///     Parses first-party C# source for the syntax gates. A gate reads the tree, not the text, so a
///     rename, a new access modifier, or a line break does not hide a copy.
/// </summary>
internal static class SourceSyntax
{
    /// <summary>
    ///     Parses every C# file whose path under <c lang="text">src/</c> starts with the prefix.
    /// </summary>
    public static IEnumerable<ParsedSource> Parse(string projectPrefix, CancellationToken cancellationToken)
    {
        var prefix = Path.Combine(RepositoryLayout.Root, "src", projectPrefix);
        foreach (var file in RepositoryLayout.SourceFiles())
        {
            if (!file.StartsWith(prefix, StringComparison.Ordinal))
            {
                continue;
            }

            using var stream = File.OpenRead(file);
            var tree = CSharpSyntaxTree.ParseText(SourceText.From(stream), path: file, cancellationToken: cancellationToken);
            yield return new ParsedSource(Path.GetRelativePath(RepositoryLayout.Root, file), tree.GetRoot(cancellationToken));
        }
    }
}
