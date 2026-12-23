using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class RepositoryAnalyzerCompatibilityTests
{
    [Theory]
    [InlineData("src/E128.Analyzers")]
    [InlineData("src/E128.Analyzers.CodeFixers")]
    [InlineData("tests/E128.Analyzers.Tests")]
    [Trait("Category", "CI")]
    public async Task Analyzers_DoNotCrash_WhenAnalyzingRepositorySources(string projectPath)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var files = SourceFiles(projectPath);
        Assert.NotEmpty(files);

        var parseOptions = new CSharpParseOptions(LanguageVersion.Preview);
        var trees = new List<SyntaxTree>(files.Length);
        foreach (var file in files)
        {
            var text = await File.ReadAllTextAsync(file, cancellationToken);
            trees.Add(CSharpSyntaxTree.ParseText(text, parseOptions, file, cancellationToken: cancellationToken));
        }
        var compilation = CSharpCompilation.Create(
            Path.GetFileName(projectPath),
            trees,
            HostReferences.All,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true));
        await AssertNoAnalyzerExceptionsAsync(compilation, cancellationToken);
        await AssertNoAnalyzerExceptionsAsync(compilation.RemoveAllReferences(), cancellationToken);
    }

    private static async Task AssertNoAnalyzerExceptionsAsync(Compilation compilation, System.Threading.CancellationToken cancellationToken)
    {
        var diagnostics = await compilation.WithAnalyzers(AllAnalyzers.Instances)
            .GetAnalyzerDiagnosticsAsync(cancellationToken);

        Assert.DoesNotContain(diagnostics, static diagnostic => string.Equals(diagnostic.Id, "AD0001", StringComparison.Ordinal));
    }

    private static string[] SourceFiles(string projectPath)
    {
        return Directory.GetFiles(Path.Combine(RepositoryRoot.Path, projectPath), "*.cs", SearchOption.AllDirectories);
    }
}
