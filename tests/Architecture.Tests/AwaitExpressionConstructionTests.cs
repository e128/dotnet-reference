using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Xunit;

namespace Architecture.Tests;

/// <summary>
///     Keeps await construction in one helper, so the receiver parenthesis rule cannot be skipped.
/// </summary>
public sealed class AwaitExpressionConstructionTests
{
    private static readonly string RepositoryRoot = FindRepositoryRoot(CurrentFile());

    [Fact]
    [Trait("Category", "CI")]
    public async Task OnlyFixSyntax_ConstructsAwaitExpressions()
    {
        var codeFixers = Path.Combine(RepositoryRoot, "src", "E128.Analyzers.CodeFixers");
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

    private static string CurrentFile([CallerFilePath] string path = "")
    {
        return path;
    }

    private static string FindRepositoryRoot(string testFilePath)
    {
        var directory = new DirectoryInfo(Path.GetDirectoryName(testFilePath)!);

        while (directory is not null
               && !File.Exists(Path.Combine(directory.FullName, "Directory.Build.props")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName
               ?? throw new InvalidOperationException("The repository root was not found.");
    }
}
