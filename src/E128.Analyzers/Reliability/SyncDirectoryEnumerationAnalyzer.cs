using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128274: Flags a synchronous directory enumeration (<c lang="csharp">GetFiles</c>,
///     <c lang="csharp">EnumerateFiles</c>, <c lang="csharp">GetDirectories</c>, and their siblings)
///     inside an <c lang="csharp">async</c> method, local function, or lambda.
/// </summary>
/// <remarks>
///     <c lang="csharp">DirectoryInfo</c> has no async sibling, so CA1849 gives no signal.
///     The call blocks the async path, and the cost grows with the directory size.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SyncDirectoryEnumerationAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128274";

    private static readonly ImmutableHashSet<string> EnumerationMethodNames = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "GetFiles",
        "EnumerateFiles",
        "GetDirectories",
        "EnumerateDirectories",
        "GetFileSystemInfos",
        "EnumerateFileSystemInfos",
        "GetFileSystemEntries",
        "EnumerateFileSystemEntries");

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Avoid synchronous directory enumeration in an async method",
        "'{0}' blocks the async path, and the cost grows with the directory size",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "DirectoryInfo and Directory have no async enumeration sibling. A synchronous enumeration in an async method blocks the caller, and the cost grows with the directory size. Move it off the async path, or stream the entries.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(Analyze, SyntaxKind.InvocationExpression);
    }

    private static void Analyze(SyntaxNodeAnalysisContext context)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        var name = InvocationNames.GetName(invocation);
        if (name is null || !EnumerationMethodNames.Contains(name))
        {
            return;
        }

        if (!AsyncContextSyntaxHelper.IsInsideAsyncContext(invocation))
        {
            return;
        }

        if (context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol method
            || method.ContainingType is not { } containingType
            || !IsDirectoryOrDirectoryInfo(containingType))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.GetLocation(), method.Name));
    }

    private static bool IsDirectoryOrDirectoryInfo(ITypeSymbol type)
    {
        return TypeSymbols.IsNamed(type, "Directory", "System.IO")
               || TypeSymbols.IsNamed(type, "DirectoryInfo", "System.IO");
    }
}
