using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using Xunit;

namespace E128.Analyzers.Tests;

/// <summary>
///     The Roslyn test harness applies fixes only to diagnostics that sit in a source file, and
///     E128326 sits in Directory.Packages.props, an additional file. These tests drive the provider
///     through a workspace instead.
/// </summary>
public sealed class CorePackageVersionAlignmentCodeFixTests
{
    private const string FilePath = "/repo/Directory.Packages.props";

    private const string Skewed = """
                                  <Project>
                                    <ItemGroup>
                                      <!-- keep this comment -->
                                      <PackageVersion   Include="Microsoft.Extensions.Hosting"    Version="10.0.14"   />
                                      <PackageVersion Include="Microsoft.Extensions.Logging" Version="10.0.15" />
                                      <PackageVersion Include="System.Text.Json" Version="10.0.5" />
                                      <PackageVersion Include="Microsoft.Extensions.Options" Version="9.0.0" />
                                      <PackageVersion Include="Microsoft.EntityFrameworkCore" Version="9.0.1" />
                                      <PackageVersion Include="Microsoft.Extensions.Http.Resilience" Version="10.0.1" />
                                    </ItemGroup>
                                  </Project>
                                  """;

    [Fact]
    [Trait("Category", "CI")]
    public async Task FixRaisesOnePinAndKeepsFormatting()
    {
        using var workspace = new AdhocWorkspace();
        var (solution, projectId) = CreateSolution(workspace, Skewed);
        var diagnostics = await AnalyzeAsync(solution, projectId);
        var hosting = diagnostics.Single(static diagnostic =>
            diagnostic.GetMessage(CultureInfo.InvariantCulture).Contains("Microsoft.Extensions.Hosting", StringComparison.Ordinal));

        var project = solution.GetProject(projectId);
        Assert.NotNull(project);
        var document = project.AdditionalDocuments.Single();
        var actions = new List<CodeAction>();
        var provider = new CorePackageVersionAlignmentCodeFixProvider();
        await provider.RegisterCodeFixesAsync(
            new CodeFixContext(document, hosting, (action, _) => actions.Add(action), CancellationToken.None));

        var fix = actions.Single();
        Assert.Equal("Align to 10.0.15", fix.Title);
        var changed = await ApplyAsync(fix, document.Id);
        Assert.Equal(
            Skewed.Replace("Version=\"10.0.14\"", "Version=\"10.0.15\"", StringComparison.Ordinal),
            changed);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task FixAllAlignsEveryGroupToItsOwnHighestVersion()
    {
        using var workspace = new AdhocWorkspace();
        var (solution, projectId) = CreateSolution(workspace, Skewed);
        var changed = await FixAllAsync(solution, FixAllScope.Project, projectId);

        var expected = ReplaceAll(
            Skewed,
            ("Version=\"10.0.14\"", "Version=\"10.0.15\""),
            ("System.Text.Json\" Version=\"10.0.5\"", "System.Text.Json\" Version=\"10.0.15\""),
            ("Microsoft.Extensions.Options\" Version=\"9.0.0\"", "Microsoft.Extensions.Options\" Version=\"9.0.1\""));
        var text = await AdditionalTextAsync(changed, projectId);
        Assert.Equal(expected, text);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task FixAllAppliesEditsWhenGroupsInterleaveInTheFile()
    {
        const string interleaved = """
                                   <Project>
                                     <ItemGroup>
                                       <PackageVersion Include="Microsoft.Extensions.Options" Version="10.0.15" />
                                       <PackageVersion Include="Microsoft.Extensions.Logging" Version="9.0.1" />
                                       <PackageVersion Include="Microsoft.Extensions.Hosting" Version="10.0.5" />
                                       <PackageVersion Include="Microsoft.Extensions.Primitives" Version="9.0.3" />
                                     </ItemGroup>
                                   </Project>
                                   """;
        using var workspace = new AdhocWorkspace();
        var (solution, projectId) = CreateSolution(workspace, interleaved);
        var changed = await FixAllAsync(solution, FixAllScope.Project, projectId, true);

        var expected = ReplaceAll(
            interleaved,
            ("Logging\" Version=\"9.0.1\"", "Logging\" Version=\"9.0.3\""),
            ("Hosting\" Version=\"10.0.5\"", "Hosting\" Version=\"10.0.15\""));
        var text = await AdditionalTextAsync(changed, projectId);
        Assert.Equal(expected, text);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task FixAllEditsASharedFileOnce()
    {
        using var workspace = new AdhocWorkspace();
        var (solution, firstId) = CreateSolution(workspace, Skewed);
        var second = solution.AddProject("Second", "Second", LanguageNames.CSharp)
            .AddAdditionalDocument("Directory.Packages.props", SourceText.From(Skewed), filePath: FilePath);
        solution = second.Project.Solution;

        var changed = await FixAllAsync(solution, FixAllScope.Solution, firstId);

        var firstText = await AdditionalTextAsync(changed, firstId);
        var secondText = await AdditionalTextAsync(changed, second.Project.Id);
        Assert.Contains("Microsoft.Extensions.Hosting\"    Version=\"10.0.15\"", firstText, StringComparison.Ordinal);
        Assert.Equal(Skewed, secondText);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task NoFix_WhenDiagnosticHasNoTargetVersion()
    {
        using var workspace = new AdhocWorkspace();
        var (solution, projectId) = CreateSolution(workspace, Skewed);
        var project = solution.GetProject(projectId);
        Assert.NotNull(project);
        var document = project.AdditionalDocuments.Single();
        var path = document.FilePath ?? document.Name;
        var diagnostic = Diagnostic.Create(
            new DiagnosticDescriptor(
                CorePackageVersionAlignmentAnalyzer.DiagnosticId,
                "Test",
                "Test",
                "Test",
                DiagnosticSeverity.Warning,
                true),
            Location.Create(path, new TextSpan(0, 0), new LinePositionSpan(
                new LinePosition(0, 0),
                new LinePosition(0, 0))));

        await NoFixAsync(document, diagnostic);
    }

    private static async Task NoFixAsync(TextDocument document, Diagnostic diagnostic)
    {
        var actions = new List<CodeAction>();
        var provider = new CorePackageVersionAlignmentCodeFixProvider();
        await provider.RegisterCodeFixesAsync(
            new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), CancellationToken.None));
        Assert.Empty(actions);
    }

    private static async Task<string> AdditionalTextAsync(Solution solution, ProjectId projectId)
    {
        var project = solution.GetProject(projectId);
        Assert.NotNull(project);
        var document = project.AdditionalDocuments.Single();
        return (await document.GetTextAsync(CancellationToken.None)).ToString();
    }

    private static (Solution Solution, ProjectId ProjectId) CreateSolution(AdhocWorkspace workspace, string props)
    {
        var project = workspace.AddProject("First", LanguageNames.CSharp);
        var document = project.AddAdditionalDocument("Directory.Packages.props", SourceText.From(props), filePath: FilePath);
        return (document.Project.Solution, project.Id);
    }

    private static async Task<ImmutableArray<Diagnostic>> AnalyzeAsync(Solution solution, ProjectId projectId)
    {
        var project = solution.GetProject(projectId);
        Assert.NotNull(project);
        var compilation = await project.GetCompilationAsync(CancellationToken.None);
        Assert.NotNull(compilation);

        var texts = ImmutableArray.CreateBuilder<AdditionalText>();
        foreach (var document in project.AdditionalDocuments)
        {
            texts.Add(new InMemoryText(
                document.FilePath ?? document.Name,
                await document.GetTextAsync(CancellationToken.None)));
        }

        var withAnalyzers = compilation.WithAnalyzers(
            [new CorePackageVersionAlignmentAnalyzer()],
            new AnalyzerOptions(texts.ToImmutable()));
        return await withAnalyzers.GetAnalyzerDiagnosticsAsync(CancellationToken.None);
    }

    private static async Task<string> ApplyAsync(CodeAction action, DocumentId documentId)
    {
        var operations = await action.GetOperationsAsync(CancellationToken.None);
        var changed = operations.OfType<ApplyChangesOperation>().Single().ChangedSolution;
        var document = changed.GetAdditionalDocument(documentId);
        Assert.NotNull(document);
        return (await document.GetTextAsync(CancellationToken.None)).ToString();
    }

    private static async Task<Solution> FixAllAsync(
        Solution solution,
        FixAllScope scope,
        ProjectId projectId,
        bool descending = false)
    {
        var provider = new CorePackageVersionAlignmentCodeFixProvider();
        var diagnostics = new Dictionary<ProjectId, ImmutableArray<Diagnostic>>();
        foreach (var project in solution.Projects)
        {
            var reported = await AnalyzeAsync(solution, project.Id);
            diagnostics[project.Id] = descending ? SortDescending(reported) : reported;
        }

        var fixProject = solution.GetProject(projectId);
        Assert.NotNull(fixProject);
        var context = new FixAllContext(
            fixProject,
            provider,
            scope,
            nameof(CorePackageVersionAlignmentCodeFixProvider),
            [CorePackageVersionAlignmentAnalyzer.DiagnosticId],
            new Diagnostics(diagnostics),
            CancellationToken.None);

        var fixAllProvider = provider.GetFixAllProvider();
        Assert.NotNull(fixAllProvider);
        var action = await fixAllProvider.GetFixAsync(context);
        Assert.NotNull(action);
        var operations = await action.GetOperationsAsync(CancellationToken.None);
        return operations.OfType<ApplyChangesOperation>().Single().ChangedSolution;
    }

    private static ImmutableArray<Diagnostic> SortDescending(ImmutableArray<Diagnostic> diagnostics)
    {
        return [.. diagnostics.OrderByDescending(static diagnostic => diagnostic.Location.SourceSpan.Start)];
    }

    private static string ReplaceAll(string source, params (string Old, string New)[] replacements)
    {
        foreach (var (oldValue, newValue) in replacements)
        {
            source = source.Replace(oldValue, newValue, StringComparison.Ordinal);
        }

        return source;
    }

    private sealed class InMemoryText(string path, SourceText text) : AdditionalText
    {
        public override string Path { get; } = path;

        public override SourceText GetText(CancellationToken cancellationToken = default)
        {
            return text;
        }
    }

    private sealed class Diagnostics(Dictionary<ProjectId, ImmutableArray<Diagnostic>> byProject) : FixAllContext.DiagnosticProvider
    {
        public override Task<IEnumerable<Diagnostic>> GetAllDiagnosticsAsync(
            Project project,
            CancellationToken cancellationToken)
        {
            return Task.FromResult<IEnumerable<Diagnostic>>(byProject[project.Id]);
        }

        public override Task<IEnumerable<Diagnostic>> GetDocumentDiagnosticsAsync(
            Document document,
            CancellationToken cancellationToken)
        {
            return Task.FromResult<IEnumerable<Diagnostic>>([]);
        }

        public override Task<IEnumerable<Diagnostic>> GetProjectDiagnosticsAsync(
            Project project,
            CancellationToken cancellationToken)
        {
            return Task.FromResult<IEnumerable<Diagnostic>>([]);
        }
    }
}
