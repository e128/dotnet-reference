using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128319: Flags a type whose base list names the obsolete
///     <c lang="csharp">Microsoft.VisualStudio.Threading.IAsyncDisposable</c> while no
///     <c lang="csharp">System.IAsyncDisposable</c> reaches the type. E128-owned equivalent of
///     VSTHRD112 from Microsoft.VisualStudio.Threading.Analyzers 18.12.1.
/// </summary>
/// <remarks>
///     The rule reports the base-list entry. It stays silent when the compilation lacks either
///     interface, because the remedy needs <c lang="csharp">System.IAsyncDisposable</c>. The
///     code fix handles a class or struct whose implicit <c lang="csharp">Task DisposeAsync()</c>
///     sits in the same type.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ObsoleteVsThreadingAsyncDisposableAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128319";

    internal const string VsThreadingMetadataName = "Microsoft.VisualStudio.Threading.IAsyncDisposable";

    internal const string BclMetadataName = "System.IAsyncDisposable";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Implement System.IAsyncDisposable",
        "Type '{0}' implements only the obsolete Microsoft.VisualStudio.Threading.IAsyncDisposable. Also implement System.IAsyncDisposable.",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "Code that checks only for System.IAsyncDisposable cannot dispose a type that implements only the obsolete interface.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static start =>
        {
            var vsThreading = MetadataTypes.Find(start.Compilation, VsThreadingMetadataName);
            var bcl = MetadataTypes.Find(start.Compilation, BclMetadataName);
            if (vsThreading.IsEmpty || bcl.IsEmpty)
            {
                return;
            }

            start.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeBaseType(nodeContext, vsThreading, bcl),
                SyntaxKind.SimpleBaseType);
        });
    }

    private static void AnalyzeBaseType(
        SyntaxNodeAnalysisContext context,
        ImmutableArray<INamedTypeSymbol> vsThreading,
        ImmutableArray<INamedTypeSymbol> bcl)
    {
        var baseType = (SimpleBaseTypeSyntax)context.Node;
        if (baseType.Parent is not BaseListSyntax { Parent: TypeDeclarationSyntax declaration })
        {
            return;
        }

        var named = context.SemanticModel.GetSymbolInfo(baseType.Type, context.CancellationToken).Symbol;
        if (!MetadataTypes.Contains(vsThreading, named))
        {
            return;
        }

        if (context.SemanticModel.GetDeclaredSymbol(declaration, context.CancellationToken) is not INamedTypeSymbol declared)
        {
            return;
        }

        foreach (var implemented in declared.AllInterfaces)
        {
            if (MetadataTypes.Contains(bcl, implemented))
            {
                return;
            }
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, baseType.Type.GetLocation(), declared.Name));
    }
}
