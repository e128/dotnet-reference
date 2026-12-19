using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class RepositoryCodeFixCompatibilityTests
{
    [Theory]
    [InlineData("src/E128.Analyzers")]
    [InlineData("src/E128.Analyzers.CodeFixers")]
    [Trait("Category", "CI")]
    public async Task CodeFixes_ProduceOperations_OnRepositoryDiagnostics(string projectPath)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var workspace = new AdhocWorkspace();
        var project = await AddProjectAsync(workspace, projectPath, cancellationToken);
        var compilation = Assert.IsType<Compilation>(await project.GetCompilationAsync(cancellationToken), exactMatch: false);
        var operationCount = await CheckFixesAsync(project, compilation, CodeFixProviders(), cancellationToken);
        Assert.True(operationCount > 0);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task CodeFixes_ProduceOperations_OnExistingFixtureDiagnostics()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var samples = await AnalyzerFixtureCoexistenceTests.ReadSamplesAsync(cancellationToken);
        var providers = CodeFixProviders();
        var actionCount = 0;
        foreach (var batch in samples.Chunk(96))
        {
            using var workspace = new AdhocWorkspace();
            var project = CreateProject(workspace);
            foreach (var sample in batch)
            {
                var text = await sample.GetTextAsync(cancellationToken);
                project = project.AddDocument("Fixture.cs", text).Project;
            }

            project = project.AddDocument("AspNetCoreMinimal.cs", TestStubs.AspNetCoreMinimal).Project;
            project = project.AddDocument("AspNetCoreAuthorization.cs", TestStubs.AspNetCoreAuthorization).Project;
            project = project.AddDocument("TensorPrimitives.cs", TestStubs.TensorPrimitives).Project;
            var compilation = Assert.IsType<Compilation>(await project.GetCompilationAsync(cancellationToken), exactMatch: false);
            actionCount += await CheckFixesAsync(project, compilation, providers, cancellationToken);
        }

        Assert.True(actionCount > 0);
    }

    private static async Task<int> CheckFixesAsync(
        Project project, Compilation compilation, Dictionary<string, ImmutableArray<CodeFixProvider>> providers,
        CancellationToken cancellationToken)
    {
        var diagnostics = await compilation.WithAnalyzers(AllAnalyzers.Instances).GetAnalyzerDiagnosticsAsync(cancellationToken);
        var operationCount = 0;
        foreach (var diagnostic in diagnostics)
        {
            if (diagnostic.Location.SourceTree is { } tree
                && project.GetDocument(tree) is { } document
                && providers.TryGetValue(diagnostic.Id, out var fixers))
            {
                foreach (var provider in fixers)
                {
                    operationCount += await CountOperationsAsync(provider, document, diagnostic, cancellationToken);
                }
            }
        }

        return operationCount;
    }

    private static async Task<int> CountOperationsAsync(
        CodeFixProvider provider,
        Document document,
        Diagnostic diagnostic,
        CancellationToken cancellationToken)
    {
        var actions = new List<CodeAction>();
        var context = new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), cancellationToken);
        await provider.RegisterCodeFixesAsync(context);
        var count = 0;
        foreach (var action in actions)
        {
            var operations = await action.GetOperationsAsync(cancellationToken);
            count += operations.Length;
        }

        return count;
    }

    private static async Task<Project> AddProjectAsync(
        AdhocWorkspace workspace,
        string projectPath,
        CancellationToken cancellationToken)
    {
        var project = CreateProject(workspace);
        foreach (var file in SourceFiles(projectPath))
        {
            var text = await File.ReadAllTextAsync(file, cancellationToken);
            project = project.AddDocument(Path.GetFileName(file), SourceText.From(text), filePath: file).Project;
        }

        return project;
    }

    private static Project CreateProject(AdhocWorkspace workspace)
    {
        return workspace.AddProject("CodeFixCompatibility", LanguageNames.CSharp)
            .WithCompilationOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true))
            .WithParseOptions(new CSharpParseOptions(LanguageVersion.Preview))
            .WithMetadataReferences(MetadataReferences());
    }

    private static IEnumerable<MetadataReference> MetadataReferences()
    {
        var trusted = Assert.IsType<string>(AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES"));
        return trusted.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(static path => MetadataReference.CreateFromFile(path));
    }

    private static Dictionary<string, ImmutableArray<CodeFixProvider>> CodeFixProviders()
    {
        return typeof(StringFormatToInterpolationCodeFixProvider).Assembly.GetExportedTypes()
            .Where(static type => !type.IsAbstract && typeof(CodeFixProvider).IsAssignableFrom(type))
            .Select(static type => (CodeFixProvider)Activator.CreateInstance(type)!)
            .SelectMany(static provider => provider.FixableDiagnosticIds.Select(id => (Id: id, Provider: provider)))
            .GroupBy(static pair => pair.Id, StringComparer.Ordinal)
            .ToDictionary(static group => group.Key, static group => group.Select(static pair => pair.Provider).ToImmutableArray(), StringComparer.Ordinal);
    }

    private static string[] SourceFiles(string projectPath)
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "E128.Reference.slnx")))
            {
                var sourceDirectory = projectPath switch
                {
                    "src/E128.Analyzers" => Path.Combine(directory.FullName, "src", "E128.Analyzers"),
                    "src/E128.Analyzers.CodeFixers" => Path.Combine(directory.FullName, "src", "E128.Analyzers.CodeFixers"),
                    _ => throw new ArgumentOutOfRangeException(nameof(projectPath)),
                };
                return Directory.GetFiles(sourceDirectory, "*.cs", SearchOption.AllDirectories);
            }
        }

        throw new InvalidOperationException("Cannot locate E128.Reference.slnx.");
    }
}
