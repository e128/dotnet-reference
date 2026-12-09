using System;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128299: Flags a using statement or using declaration whose resource is a
///     <c lang="csharp">Task&lt;T&gt;</c> of a disposable result. <c lang="csharp">Task</c> implements
///     <c lang="csharp">IDisposable</c>, so the statement disposes the task and leaves the result
///     undisposed. Ported from Microsoft.VisualStudio.Threading.Analyzers VSTHRD107.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class AwaitTaskInUsingExpressionAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128299";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Task is disposed instead of its result",
        "The using resource is a Task of a disposable result. Await the task so the result is disposed, not the task.",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "Task implements IDisposable, so a using statement accepts a Task<T> without an error. The statement then " +
        "disposes the task, and the awaited result is never released. Add await to the using expression or to the " +
        "variable initializer.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeUsingStatement, SyntaxKind.UsingStatement);
        context.RegisterSyntaxNodeAction(AnalyzeUsingDeclaration, SyntaxKind.LocalDeclarationStatement);
    }

    /// <summary>
    ///     Returns true when <paramref name="type" /> is, or derives from, the framework
    ///     <c lang="csharp">Task&lt;T&gt;</c> and the result type <paramref name="result" /> is disposable.
    /// </summary>
    internal static bool TryGetDisposableResult(ITypeSymbol? type, [NotNullWhen(true)] out ITypeSymbol? result)
    {
        result = null;
        if (TypeSymbols.FindBaseType(type, TaskTypes.IsGenericTask) is not INamedTypeSymbol task)
        {
            return false;
        }

        var argument = task.TypeArguments[0];
        if (!IsDisposableType(argument))
        {
            return false;
        }

        result = argument;
        return true;
    }

    private static void AnalyzeUsingStatement(SyntaxNodeAnalysisContext context)
    {
        var statement = (UsingStatementSyntax)context.Node;
        if (statement.AwaitKeyword.IsKind(SyntaxKind.AwaitKeyword))
        {
            return;
        }

        if (statement.Expression is { } expression)
        {
            Check(context, expression);
            return;
        }

        CheckDeclaration(context, statement.Declaration);
    }

    private static void AnalyzeUsingDeclaration(SyntaxNodeAnalysisContext context)
    {
        var statement = (LocalDeclarationStatementSyntax)context.Node;
        if (!statement.UsingKeyword.IsKind(SyntaxKind.UsingKeyword)
            || statement.AwaitKeyword.IsKind(SyntaxKind.AwaitKeyword))
        {
            return;
        }

        CheckDeclaration(context, statement.Declaration);
    }

    private static void CheckDeclaration(SyntaxNodeAnalysisContext context, VariableDeclarationSyntax? declaration)
    {
        if (declaration is null)
        {
            return;
        }

        foreach (var variable in declaration.Variables)
        {
            if (variable.Initializer?.Value is { } value)
            {
                Check(context, value);
            }
        }
    }

    private static void Check(SyntaxNodeAnalysisContext context, ExpressionSyntax expression)
    {
        var type = context.SemanticModel.GetTypeInfo(expression, context.CancellationToken).Type;
        if (!TryGetDisposableResult(type, out _))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, expression.GetLocation()));
    }

    private static bool IsDisposableType(ITypeSymbol type)
    {
        return type.SpecialType is SpecialType.System_IDisposable
               || type.AllInterfaces.Any(static iface => iface.SpecialType is SpecialType.System_IDisposable)
               || (type is ITypeParameterSymbol parameter && parameter.ConstraintTypes.Any(IsDisposableType));
    }
}
