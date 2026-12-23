using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Testing;

namespace E128.Analyzers.Tests;

/// <summary>
///     Plumbing shared by the analyzer and code fix runners. One place applies the unsafe switch,
///     the language version, the diagnostic suppressions, the extra sources, and the extra references
///     that a rule test needs.
/// </summary>
internal static class CompilationSettings
{
    internal static void Configure(
        AnalyzerTest<DefaultVerifier> test,
        bool allowUnsafe,
        LanguageVersion? languageVersion,
        IEnumerable<string>? suppressedDiagnosticIds)
    {
        if (allowUnsafe)
        {
            test.SolutionTransforms.Add(AllowUnsafe);
        }

        if (languageVersion is null && suppressedDiagnosticIds is null)
        {
            return;
        }

        test.SolutionTransforms.Add((solution, projectId) =>
            Apply(solution, projectId, languageVersion, suppressedDiagnosticIds));
    }

    internal static void AddSources(SolutionState state, IEnumerable<string>? sources)
    {
        if (sources is null)
        {
            return;
        }

        foreach (var source in sources)
        {
            state.Sources.Add(source);
        }
    }

    internal static void AddAdditionalReferences(SolutionState state, IEnumerable<MetadataReference>? references)
    {
        if (references is null)
        {
            return;
        }

        foreach (var reference in references)
        {
            state.AdditionalReferences.Add(reference);
        }
    }

    internal static Solution Apply(
        Solution solution,
        ProjectId projectId,
        LanguageVersion? languageVersion,
        IEnumerable<string>? suppressedDiagnosticIds)
    {
        var project = solution.GetProject(projectId);
        if (project?.ParseOptions is not CSharpParseOptions parseOptions)
        {
            return solution;
        }

        if (languageVersion is { } version)
        {
            solution = solution.WithProjectParseOptions(projectId, parseOptions.WithLanguageVersion(version));
        }

        if (suppressedDiagnosticIds is null
            || project.CompilationOptions is not CSharpCompilationOptions compilationOptions)
        {
            return solution;
        }

        var suppressions = compilationOptions.SpecificDiagnosticOptions;
        foreach (var id in suppressedDiagnosticIds)
        {
            suppressions = suppressions.Add(id, ReportDiagnostic.Suppress);
        }

        return solution.WithProjectCompilationOptions(
            projectId,
            compilationOptions.WithSpecificDiagnosticOptions(suppressions));
    }

    private static Solution AllowUnsafe(Solution solution, ProjectId projectId)
    {
        return solution.GetProject(projectId)?.CompilationOptions is CSharpCompilationOptions compilationOptions
            ? solution.WithProjectCompilationOptions(
                projectId,
                compilationOptions.WithAllowUnsafe(true))
            : solution;
    }
}
