using System;
using System.Collections.Immutable;
using E128.Analyzers.Testing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128287: Flags an expression statement that creates a disposable and discards it. The
///     resource survives until the finalizer runs, if the type has one. Ported from
///     IDisposableAnalyzers IDISP004.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DiscardedDisposableCreationAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128287";

    private const string DisposableTypeName = "System.IDisposable";

    private const string AsyncDisposableTypeName = "System.IAsyncDisposable";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Created disposable is discarded",
        "The created disposable is discarded. Dispose it, or pass it to an owner.",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "An expression statement drops a disposable that no one owns. The resource survives until the finalizer runs, if it has one. Ported from IDisposableAnalyzers IDISP004.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(OnCompilationStart);
    }

    private static void OnCompilationStart(CompilationStartAnalysisContext context)
    {
        if (XunitTestHelper.IsTestCompilation(context.Compilation, context.CancellationToken))
        {
            return;
        }

        var disposable = context.Compilation.GetTypeByMetadataName(DisposableTypeName);
        var asyncDisposable = context.Compilation.GetTypeByMetadataName(AsyncDisposableTypeName);

        if (disposable is null && asyncDisposable is null)
        {
            return;
        }

        context.RegisterSyntaxNodeAction(
            nodeContext => AnalyzeStatement(nodeContext, disposable, asyncDisposable),
            SyntaxKind.ExpressionStatement);
    }

    private static void AnalyzeStatement(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol? disposable,
        INamedTypeSymbol? asyncDisposable)
    {
        var statement = (ExpressionStatementSyntax)context.Node;
        var expression = Unwrap(statement.Expression);

        if (expression is not (ObjectCreationExpressionSyntax
                or ImplicitObjectCreationExpressionSyntax
                or InvocationExpressionSyntax)
            || context.SemanticModel.GetTypeInfo(expression, context.CancellationToken).Type
            is not { } type
            || !IsDisposable(type, disposable, asyncDisposable))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, expression.GetLocation()));
    }

    private static bool IsDisposable(
        ITypeSymbol type,
        INamedTypeSymbol? disposable,
        INamedTypeSymbol? asyncDisposable)
    {
        return !IsTaskLike(type)
               && (Implements(type, disposable) || Implements(type, asyncDisposable));
    }

    private static bool IsTaskLike(ITypeSymbol type)
    {
        return TypeSymbols.IsNamed(type, "Task", "System.Threading.Tasks")
               || TypeSymbols.IsNamed(type, "ValueTask", "System.Threading.Tasks");
    }

    private static bool Implements(ITypeSymbol type, INamedTypeSymbol? interfaceType)
    {
        if (interfaceType is null)
        {
            return false;
        }

        if (SymbolEqualityComparer.Default.Equals(type, interfaceType))
        {
            return true;
        }

        foreach (var implemented in type.AllInterfaces)
        {
            if (SymbolEqualityComparer.Default.Equals(implemented, interfaceType))
            {
                return true;
            }
        }

        return false;
    }

    private static ExpressionSyntax Unwrap(ExpressionSyntax expression)
    {
        var current = expression;

        while (current is ParenthesizedExpressionSyntax parenthesized)
        {
            current = parenthesized.Expression;
        }

        return current;
    }
}
