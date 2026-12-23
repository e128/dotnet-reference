using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Testing;
using Microsoft.CodeAnalysis.Text;

namespace E128.Analyzers.Tests;

/// <summary>
///     Shared runner for the analyzer test suite. One place owns the default reference
///     assemblies, the optional files, and the compilation switches.
/// </summary>
internal static class AnalyzerTestRunner
{
    internal static async Task VerifyAsync<TAnalyzer>(
        string code,
        DiagnosticResult[]? expected = null,
        AnalyzerTestOptions? options = null)
        where TAnalyzer : DiagnosticAnalyzer, new()
    {
        options ??= new AnalyzerTestOptions();
        var test = new MessageCheckedAnalyzerTest<TAnalyzer>
        {
            TestCode = code,
            ReferenceAssemblies = options.References ?? TestReferences.Default,
            MarkupOptions = options.MarkupOptions
        };

        Configure(test, options);

        if (expected is not null)
        {
            test.ExpectedDiagnostics.AddRange(expected);
        }

        await test.RunAsync(Xunit.TestContext.Current.CancellationToken);
        test.AssertMessageArguments(options.MessageArguments);
    }

    internal static Task VerifyAsync<TAnalyzer>(
        string[] sources,
        DiagnosticResult[]? expected = null)
        where TAnalyzer : DiagnosticAnalyzer, new()
    {
        return VerifyAsync<TAnalyzer>(
            string.Empty,
            expected,
            new AnalyzerTestOptions { Sources = sources });
    }

    internal static Task VerifyAsync<TAnalyzer>(
        string code,
        DiagnosticResult expected,
        AnalyzerTestOptions? options = null)
        where TAnalyzer : DiagnosticAnalyzer, new()
    {
        return VerifyAsync<TAnalyzer>(code, [expected], options);
    }

    internal static Task VerifyAsync<TAnalyzer>(
        string code,
        DiagnosticResult first,
        DiagnosticResult second,
        AnalyzerTestOptions? options = null)
        where TAnalyzer : DiagnosticAnalyzer, new()
    {
        return VerifyAsync<TAnalyzer>(code, [first, second], options);
    }

    private static void Configure<TAnalyzer>(
        CSharpAnalyzerTest<TAnalyzer, DefaultVerifier> test,
        AnalyzerTestOptions options)
        where TAnalyzer : DiagnosticAnalyzer, new()
    {
        if (options.CompilerDiagnostics is { } diagnostics)
        {
            test.CompilerDiagnostics = diagnostics;
        }

        if (options.TestBehaviors is not TestBehaviors.None)
        {
            test.TestBehaviors = options.TestBehaviors;
        }

        if (options.AnalyzerConfig is { } config)
        {
            test.TestState.AnalyzerConfigFiles.Add((config.Name, config.Content));
        }

        if (options.OutputKind is { } outputKind)
        {
            test.TestState.OutputKind = outputKind;
        }

        AddAdditionalFiles(test.TestState, options.AdditionalFiles);
        CompilationSettings.AddAdditionalReferences(test.TestState, options.AdditionalReferences);
        CompilationSettings.Configure(test, options.AllowUnsafe, options.LanguageVersion, options.SuppressedDiagnosticIds);
        CompilationSettings.AddSources(test.TestState, options.Sources);
    }

    private static void AddAdditionalFiles(
        SolutionState state,
        IEnumerable<(string Name, string Content)>? additionalFiles)
    {
        if (additionalFiles is null)
        {
            return;
        }

        foreach (var (name, content) in additionalFiles)
        {
            state.AdditionalFiles.Add((name, SourceText.From(content)));
        }
    }

}
