using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Xunit;

namespace Architecture.Tests;

/// <summary>
///     Keeps await construction in one helper, so the receiver parenthesis rule cannot be skipped.
/// </summary>
public sealed class AwaitExpressionConstructionTests
{
    [Fact]
    [Trait("Category", "CI")]
    public async Task OnlyFixSyntax_ConstructsAwaitExpressions()
    {
        var codeFixers = Path.Combine(RepositoryLayout.Root, "src", "E128.Analyzers.CodeFixers");
        var offenders = new List<string>();

        foreach (var file in EnumerateSourceFiles(codeFixers))
        {
            if (string.Equals(Path.GetFileName(file), "FixSyntax.cs", StringComparison.Ordinal))
            {
                continue;
            }

            var text = await File.ReadAllTextAsync(file, TestContext.Current.CancellationToken);
            if (text.Contains("SyntaxFactory.AwaitExpression", StringComparison.Ordinal))
            {
                offenders.Add(Path.GetRelativePath(codeFixers, file));
            }
        }

        Assert.Empty(offenders);
    }

    private static IEnumerable<string> EnumerateSourceFiles(string root)
    {
        return Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories);
    }
}
