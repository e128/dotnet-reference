using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Testing;

namespace E128.Analyzers.Tests;

/// <summary>
///     Shared runner for the code fix test suite. One place owns the default
///     reference assemblies and the fix-all iteration settings.
/// </summary>
internal static class CodeFixTestRunner
{
    /// <summary>
    ///     Options that also validate compiler warnings. A consumer build sets
    ///     <c lang="csharp">TreatWarningsAsErrors</c>, so a fix whose output warns fails that build.
    ///     Use these options for a fixer that synthesizes code.
    /// </summary>
    internal static readonly CodeFixTestOptions StrictWarnings = new()
    {
        CompilerDiagnostics = CompilerDiagnostics.Warnings,
        ResidualDiagnosticIds = [],
    };

    internal static async Task RunAsync<TAnalyzer, TFixer>(
        string source,
        string fixedCode,
        ReferenceAssemblies? references = null,
        DiagnosticResult[]? expected = null,
        MarkupOptions markupOptions = MarkupOptions.None,
        CodeFixTestBehaviors behaviors = CodeFixTestBehaviors.None,
        CodeFixTestOptions? options = null)
        where TAnalyzer : DiagnosticAnalyzer, new()
        where TFixer : CodeFixProvider, new()
    {
        options ??= new CodeFixTestOptions();
        var test = new CSharpCodeFixTest<TAnalyzer, TFixer, DefaultVerifier>
        {
            TestCode = source,
            FixedCode = fixedCode,
            ReferenceAssemblies = references ?? ReferenceAssemblies.Net.Net100,
            MarkupOptions = markupOptions,
        };

        if (behaviors is not CodeFixTestBehaviors.None)
        {
            test.CodeFixTestBehaviors = behaviors;
        }

        if (expected is not null)
        {
            test.ExpectedDiagnostics.AddRange(expected);
        }

        ApplyOptions(test, options);

        var cancellationToken = Xunit.TestContext.Current.CancellationToken;
        await test.RunAsync(cancellationToken);

        if (options.ResidualDiagnosticIds is not { } allowed)
        {
            return;
        }

        await AssertNoNewDiagnosticsAsync(
            source,
            fixedCode,
            references,
            options,
            allowed,
            new TFixer().FixableDiagnosticIds,
            cancellationToken);
    }

    /// <summary>
    ///     Runs every analyzer over the source and over the fixed text, then fails
    ///     on a rule that the fixed text reports and the source did not. A fix that
    ///     clears its own rule and trips another one now fails here. A rule the
    ///     input already tripped stays quiet, because the test snippet, not the
    ///     fix, owns that diagnostic.
    /// </summary>
    private static async Task AssertNoNewDiagnosticsAsync(
        string source,
        string fixedCode,
        ReferenceAssemblies? references,
        CodeFixTestOptions options,
        IEnumerable<string> allowed,
        IEnumerable<string> fixedIds,
        CancellationToken cancellationToken)
    {
        var before = await AnalyzerIdsAsync(source, references, options, cancellationToken);
        var after = await AnalyzerIdsAsync(fixedCode, references, options, cancellationToken);

        var allowedSet = new HashSet<string>(allowed, StringComparer.Ordinal);
        var unexpected = after
            .Where(id => !before.Contains(id) && !allowedSet.Contains(id))
            .Order(StringComparer.Ordinal)
            .ToArray();

        Xunit.Assert.True(
            unexpected is [],
            "The fixed code reports rules the source does not:" + Environment.NewLine
            + string.Join(Environment.NewLine, unexpected));

        if (string.Equals(source, fixedCode, StringComparison.Ordinal) || options.FixedExpected is not null)
        {
            return;
        }

        var fixedSet = new HashSet<string>(fixedIds, StringComparer.Ordinal);
        var stillReported = after
            .Where(fixedSet.Contains)
            .Order(StringComparer.Ordinal)
            .ToArray();

        Xunit.Assert.True(
            stillReported is [],
            "The fixed code still reports the rule the fixer repairs:" + Environment.NewLine
            + string.Join(Environment.NewLine, stillReported));
    }

    private static async Task<HashSet<string>> AnalyzerIdsAsync(
        string code,
        ReferenceAssemblies? references,
        CodeFixTestOptions options,
        CancellationToken cancellationToken)
    {
        var resolved = await (references ?? ReferenceAssemblies.Net.Net100)
            .ResolveAsync(LanguageNames.CSharp, cancellationToken);
        var extra = options.AdditionalReferences ?? [];
        var tree = CSharpSyntaxTree.ParseText(
            StripMarkup(code),
            new CSharpParseOptions(options.LanguageVersion ?? LanguageVersion.Preview),
            path: "Residual.cs",
            encoding: null,
            cancellationToken: cancellationToken);
        var compilation = CSharpCompilation.Create(
            "Residual",
            [tree],
            [.. resolved, .. extra],
            new CSharpCompilationOptions(
                options.OutputKind ?? OutputKind.DynamicallyLinkedLibrary,
                allowUnsafe: options.AllowUnsafe ?? false,
                nullableContextOptions: NullableContextOptions.Enable));

        var analyzerOptions = new CompilationWithAnalyzersOptions(
            new AnalyzerOptions([]),
            static (_, _, _) => { },
            concurrentAnalysis: false,
            logAnalyzerExecutionTime: false,
            reportSuppressedDiagnostics: false);

        var diagnostics = await compilation
            .WithAnalyzers(AllAnalyzers.Instances, analyzerOptions)
            .GetAnalyzerDiagnosticsAsync(cancellationToken);

        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var diagnostic in diagnostics)
        {
            if (diagnostic.Id.StartsWith("E128", StringComparison.Ordinal))
            {
                ids.Add(diagnostic.Id);
            }
        }

        return ids;
    }

    /// <summary>
    ///     Removes the test framework markup so the text compiles. A span opens
    ///     with a bracket and a pipe, and an ID-tagged span opens with a brace,
    ///     a pipe, and the ID followed by a colon. Both close with a pipe and a
    ///     bracket or brace.
    /// </summary>
    private static string StripMarkup(string code)
    {
        var result = new StringBuilder(code.Length);
        var index = 0;

        while (index < code.Length)
        {
            if (code[index] == '[' && index + 1 < code.Length && code[index + 1] == '|')
            {
                index += 2;
                continue;
            }

            if (code[index] == '|' && index + 1 < code.Length && (code[index + 1] == ']' || code[index + 1] == '}'))
            {
                index += 2;
                continue;
            }

            if (code[index] == '{' && index + 1 < code.Length && code[index + 1] == '|')
            {
                var colon = code.IndexOf(':', index + 2, StringComparison.Ordinal);
                if (colon >= 0)
                {
                    index = colon + 1;
                    continue;
                }
            }

            result.Append(code[index]);
            index++;
        }

        return result.ToString();
    }

    private static void ApplyOptions<TAnalyzer, TFixer>(
        CSharpCodeFixTest<TAnalyzer, TFixer, DefaultVerifier> test,
        CodeFixTestOptions options)
        where TAnalyzer : DiagnosticAnalyzer, new()
        where TFixer : CodeFixProvider, new()
    {
        if (options.FixAllIterations is { } iterations)
        {
            test.NumberOfFixAllIterations = iterations;
        }

        if (options.FixAllInDocumentIterations is { } inDocumentIterations)
        {
            test.NumberOfFixAllInDocumentIterations = inDocumentIterations;
        }

        if (options.CompilerDiagnostics is { } compilerDiagnostics)
        {
            test.CompilerDiagnostics = compilerDiagnostics;
        }

        if (options.TestBehaviors is not TestBehaviors.None)
        {
            test.TestBehaviors = options.TestBehaviors;
        }

        if (options.CodeActionEquivalenceKey is { } equivalenceKey)
        {
            test.CodeActionEquivalenceKey = equivalenceKey;
        }

        if (options.CodeActionIndex is { } actionIndex)
        {
            test.CodeActionIndex = actionIndex;
        }

        test.MarkupOptions = options.MarkupOptions ?? test.MarkupOptions;

        if (options.AllowUnsafe is true)
        {
            test.SolutionTransforms.Add(AllowUnsafe);
        }

        if (options.AnalyzerConfig is { } config)
        {
            test.TestState.AnalyzerConfigFiles.Add((config.Name, config.Content));
            test.FixedState.AnalyzerConfigFiles.Add((config.Name, config.Content));
        }

        if (options.OutputKind is { } outputKind)
        {
            test.TestState.OutputKind = outputKind;
        }

        if (options.FixedExpected is not null)
        {
            test.FixedState.ExpectedDiagnostics.AddRange(options.FixedExpected);
        }

        AddSources(test, options.Sources);
        AddDocuments(test, options.Documents);
        AddReferences(test, options.AdditionalReferences);
        AddCompilationSettings(test, options);
    }

    private static void AddDocuments<TAnalyzer, TFixer>(
        CSharpCodeFixTest<TAnalyzer, TFixer, DefaultVerifier> test,
        IEnumerable<(string Name, string Source, string FixedSource)>? documents)
        where TAnalyzer : DiagnosticAnalyzer, new()
        where TFixer : CodeFixProvider, new()
    {
        if (documents is null)
        {
            return;
        }

        foreach (var (name, source, fixedSource) in documents)
        {
            test.TestState.Sources.Add((name, source));
            test.FixedState.Sources.Add((name, fixedSource));
        }
    }

    private static void AddReferences<TAnalyzer, TFixer>(
        CSharpCodeFixTest<TAnalyzer, TFixer, DefaultVerifier> test,
        IEnumerable<MetadataReference>? references)
        where TAnalyzer : DiagnosticAnalyzer, new()
        where TFixer : CodeFixProvider, new()
    {
        if (references is null)
        {
            return;
        }

        foreach (var reference in references)
        {
            test.TestState.AdditionalReferences.Add(reference);
            test.FixedState.AdditionalReferences.Add(reference);
        }
    }

    private static void AddSources<TAnalyzer, TFixer>(
        CSharpCodeFixTest<TAnalyzer, TFixer, DefaultVerifier> test,
        IEnumerable<string>? sources)
        where TAnalyzer : DiagnosticAnalyzer, new()
        where TFixer : CodeFixProvider, new()
    {
        if (sources is null)
        {
            return;
        }

        foreach (var extraSource in sources)
        {
            test.TestState.Sources.Add(extraSource);
            test.FixedState.Sources.Add(extraSource);
        }
    }

    private static void AddCompilationSettings<TAnalyzer, TFixer>(
        CSharpCodeFixTest<TAnalyzer, TFixer, DefaultVerifier> test,
        CodeFixTestOptions options)
        where TAnalyzer : DiagnosticAnalyzer, new()
        where TFixer : CodeFixProvider, new()
    {
        if (options.LanguageVersion is null && options.SuppressedDiagnosticIds is null)
        {
            return;
        }

        test.SolutionTransforms.Add((solution, projectId) =>
            CompilationSettings.Apply(
                solution,
                projectId,
                options.LanguageVersion,
                options.SuppressedDiagnosticIds));
    }

    /// <summary>
    ///     Runs a rewrite that keeps the diagnostic. Markup in the fixed code supplies the
    ///     diagnostics that survive the rewrite.
    /// </summary>
    /// <typeparam name="TAnalyzer">The analyzer under test.</typeparam>
    /// <typeparam name="TFixer">The fixer under test.</typeparam>
    internal static Task RunKeepDiagnosticAsync<TAnalyzer, TFixer>(string source, string fixedCode)
        where TAnalyzer : DiagnosticAnalyzer, new()
        where TFixer : CodeFixProvider, new()
    {
        var test = new CSharpCodeFixTest<TAnalyzer, TFixer, DefaultVerifier>
        {
            TestCode = source,
            FixedCode = fixedCode,
            ReferenceAssemblies = ReferenceAssemblies.Net.Net100,
        };

        test.FixedState.MarkupHandling = MarkupMode.Allow;
        return test.RunAsync(Xunit.TestContext.Current.CancellationToken);
    }

    /// <summary>
    ///     Asserts that the fixer leaves the code unchanged. Any diagnostic in
    ///     <paramref name="expected"/> decides whether the analyzer itself still fires.
    /// </summary>
    /// <typeparam name="TAnalyzer">The analyzer under test.</typeparam>
    /// <typeparam name="TFixer">The fixer that must keep the code unchanged.</typeparam>
    internal static Task NoFixAsync<TAnalyzer, TFixer>(
        string source,
        ReferenceAssemblies? references = null,
        CodeFixTestBehaviors behaviors = CodeFixTestBehaviors.None,
        params DiagnosticResult[] expected)
        where TAnalyzer : DiagnosticAnalyzer, new()
        where TFixer : CodeFixProvider, new()
    {
        return NoFixCoreAsync<TAnalyzer, TFixer>(source, references, behaviors, null, expected);
    }

    /// <summary>
    ///     The form of <see cref="NoFixAsync{TAnalyzer, TFixer}(string, ReferenceAssemblies?, CodeFixTestBehaviors, DiagnosticResult[])" />
    ///     that applies non-default test options.
    /// </summary>
    /// <typeparam name="TAnalyzer">The analyzer under test.</typeparam>
    /// <typeparam name="TFixer">The fixer that must keep the code unchanged.</typeparam>
    internal static Task NoFixAsync<TAnalyzer, TFixer>(
        string source,
        CodeFixTestOptions options,
        params DiagnosticResult[] expected)
        where TAnalyzer : DiagnosticAnalyzer, new()
        where TFixer : CodeFixProvider, new()
    {
        return NoFixCoreAsync<TAnalyzer, TFixer>(
            source,
            null,
            CodeFixTestBehaviors.None,
            options,
            expected);
    }

    private static Task NoFixCoreAsync<TAnalyzer, TFixer>(
        string source,
        ReferenceAssemblies? references,
        CodeFixTestBehaviors behaviors,
        CodeFixTestOptions? options,
        DiagnosticResult[] expected)
        where TAnalyzer : DiagnosticAnalyzer, new()
        where TFixer : CodeFixProvider, new()
    {
        var test = new CSharpCodeFixTest<TAnalyzer, TFixer, DefaultVerifier>
        {
            TestCode = source,
            FixedCode = source,
            ReferenceAssemblies = references ?? ReferenceAssemblies.Net.Net100,
        };

        if (behaviors is not CodeFixTestBehaviors.None)
        {
            test.CodeFixTestBehaviors = behaviors;
        }

        ApplyOptions(test, options ?? new CodeFixTestOptions());
        test.ExpectedDiagnostics.AddRange(expected);
        return test.RunAsync(Xunit.TestContext.Current.CancellationToken);
    }

    /// <summary>
    ///     Solution transform that turns on unsafe compilation for the test project.
    /// </summary>
    internal static Solution AllowUnsafe(Solution solution, ProjectId projectId)
    {
        return solution.GetProject(projectId)?.CompilationOptions is CSharpCompilationOptions options
            ? solution.WithProjectCompilationOptions(projectId, options.WithAllowUnsafe(true))
            : solution;
    }
}
