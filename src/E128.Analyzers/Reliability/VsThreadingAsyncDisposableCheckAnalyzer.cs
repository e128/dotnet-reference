using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128320: Flags a type test, cast, or <c lang="csharp">as</c> conversion to the obsolete
///     <c lang="csharp">Microsoft.VisualStudio.Threading.IAsyncDisposable</c> in a member that never
///     tests for <c lang="csharp">System.IAsyncDisposable</c>. E128-owned equivalent of VSTHRD113
///     from Microsoft.VisualStudio.Threading.Analyzers 18.12.1.
/// </summary>
/// <remarks>
///     The scope is one member body, including its lambdas and local functions. A switch or
///     property pattern that names either interface counts as a test. The rule carries no code
///     fix, because the second branch depends on the surrounding control flow.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class VsThreadingAsyncDisposableCheckAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128320";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Check for System.IAsyncDisposable",
        "This member tests for the obsolete Microsoft.VisualStudio.Threading.IAsyncDisposable but never for System.IAsyncDisposable. Add the second test.",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "A member that tests for only the obsolete interface skips every object that implements only System.IAsyncDisposable.");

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
            var vsThreading = MetadataTypes.Find(
                start.Compilation,
                ObsoleteVsThreadingAsyncDisposableAnalyzer.VsThreadingMetadataName);
            var bcl = MetadataTypes.Find(start.Compilation, ObsoleteVsThreadingAsyncDisposableAnalyzer.BclMetadataName);
            if (vsThreading.IsEmpty || bcl.IsEmpty)
            {
                return;
            }

            start.RegisterOperationBlockAction(blockContext => AnalyzeBlocks(blockContext, vsThreading, bcl));
        });
    }

    private static void AnalyzeBlocks(
        OperationBlockAnalysisContext context,
        ImmutableArray<INamedTypeSymbol> vsThreading,
        ImmutableArray<INamedTypeSymbol> bcl)
    {
        List<SyntaxNode>? vsThreadingChecks = null;
        var checksBcl = false;

        foreach (var block in context.OperationBlocks)
        {
            foreach (var operation in block.DescendantsAndSelf())
            {
                if (!TryGetCheckedType(operation, out var checkedType, out var syntax))
                {
                    continue;
                }

                if (MetadataTypes.Contains(bcl, checkedType))
                {
                    checksBcl = true;
                }
                else if (MetadataTypes.Contains(vsThreading, checkedType))
                {
                    vsThreadingChecks ??= [];
                    vsThreadingChecks.Add(syntax);
                }
            }
        }

        if (checksBcl || vsThreadingChecks is null)
        {
            return;
        }

        foreach (var syntax in vsThreadingChecks)
        {
            context.ReportDiagnostic(Diagnostic.Create(Rule, syntax.GetLocation()));
        }
    }

    private static bool TryGetCheckedType(IOperation operation, out ITypeSymbol? checkedType, out SyntaxNode syntax)
    {
        checkedType = null;
        syntax = operation.Syntax;
        switch (operation)
        {
            case IIsTypeOperation isType:
                checkedType = isType.TypeOperand;
                return true;
            case IConversionOperation { IsImplicit: false } conversion
                when conversion.Syntax is CastExpressionSyntax || conversion.Syntax.IsKind(SyntaxKind.AsExpression):
                checkedType = conversion.Type;
                return true;
            case IDeclarationPatternOperation declaration:
                checkedType = declaration.MatchedType;
                syntax = PatternSyntax(declaration);
                return true;
            case ITypePatternOperation typePattern:
                checkedType = typePattern.MatchedType;
                syntax = PatternSyntax(typePattern);
                return true;
            case IRecursivePatternOperation recursive:
                checkedType = recursive.MatchedType;
                syntax = PatternSyntax(recursive);
                return true;
            default:
                return false;
        }
    }

    private static SyntaxNode PatternSyntax(IPatternOperation pattern)
    {
        return pattern.Parent is IIsPatternOperation isPattern ? isPattern.Syntax : pattern.Syntax;
    }
}
