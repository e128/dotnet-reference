using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128302: Flags a synchronous wait that E128008 does not own: <c lang="csharp">Task.Wait</c>,
///     <c lang="csharp">Task.WaitAll</c>, <c lang="csharp">Task.WaitAny</c>, and
///     <c lang="csharp">GetResult</c> on a configured task awaiter. E128008 owns
///     <c lang="csharp">Task.Result</c> and <c lang="csharp">Task.GetAwaiter</c>, so this rule
///     skips both. E128 equivalent of Microsoft.VisualStudio.Threading.Analyzers VSTHRD002. The
///     rule stays silent inside a method that returns a task, inside a static
///     <c lang="csharp">Main</c>, inside <c lang="csharp">Dispose</c>, and when the task is
///     provably complete.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class BlockingTaskWaitAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128302";

    private const string TasksNamespace = "System.Threading.Tasks";
    private const string CompilerServicesNamespace = "System.Runtime.CompilerServices";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Avoid blocking waits on a Task",
        "'{0}' blocks the calling thread until the task finishes and can deadlock. Await the task, or run it with JoinableTaskFactory.Run.",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "A synchronous wait on a task can deadlock when the task needs the blocked thread to finish. " +
        "Await the task from an async method, or wait with JoinableTaskFactory.Run. E128008 reports Task.Result " +
        "and Task.GetAwaiter. This rule reports Task.Wait, Task.WaitAll, Task.WaitAny, and GetResult on a " +
        "configured awaiter.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    private enum BlockingKind
    {
        None = 0,
        Wait = 1,
        WaitMany = 2,
        ConfiguredResult = 3,
    }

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

        if (ThreadingInvocationSyntax.GetNameNode(invocation) is not { } nameNode)
        {
            return;
        }

        var kind = ClassifyName(nameNode.Identifier.ValueText);
        if (kind is BlockingKind.None)
        {
            return;
        }

        var model = context.SemanticModel;
        var cancellationToken = context.CancellationToken;
        if (model.GetSymbolInfo(invocation, cancellationToken).Symbol is not IMethodSymbol method
            || !Matches(kind, method))
        {
            return;
        }

        if (IsEntryPointOrDispose(invocation) || IsInTaskReturningFunction(invocation, model, cancellationToken))
        {
            return;
        }

        if (IsProvenComplete(kind, invocation, model, cancellationToken))
        {
            return;
        }

        var displayName = kind is BlockingKind.ConfiguredResult
            ? method.ContainingType.Name + "." + method.Name
            : "Task." + method.Name;
        context.ReportDiagnostic(Diagnostic.Create(Rule, nameNode.GetLocation(), displayName));
    }

    private static BlockingKind ClassifyName(string name)
    {
        return name switch
        {
            "Wait" => BlockingKind.Wait,
            "WaitAll" or "WaitAny" => BlockingKind.WaitMany,
            "GetResult" => BlockingKind.ConfiguredResult,
            _ => BlockingKind.None,
        };
    }

    private static bool Matches(BlockingKind kind, IMethodSymbol method)
    {
        return kind switch
        {
            BlockingKind.None => false,
            BlockingKind.Wait => !method.IsStatic && IsTask(method.ContainingType),
            BlockingKind.WaitMany => method.IsStatic && IsTask(method.ContainingType),
            BlockingKind.ConfiguredResult => IsConfiguredAwaiter(method.ContainingType),
            _ => false,
        };
    }

    private static bool IsTask(INamedTypeSymbol? type)
    {
        return TypeSymbols.IsNamed(type, "Task", TasksNamespace);
    }

    private static bool IsConfiguredAwaiter(INamedTypeSymbol? type)
    {
        if (type?.ContainingType is not { } outer
            || !TypeSymbols.IsNamed(outer, outer.Name, CompilerServicesNamespace))
        {
            return false;
        }

        return (string.Equals(type.Name, "ConfiguredTaskAwaiter", StringComparison.Ordinal)
                && string.Equals(outer.Name, "ConfiguredTaskAwaitable", StringComparison.Ordinal))
               || (string.Equals(type.Name, "ConfiguredValueTaskAwaiter", StringComparison.Ordinal)
                   && string.Equals(outer.Name, "ConfiguredValueTaskAwaitable", StringComparison.Ordinal));
    }

    private static bool IsEntryPointOrDispose(SyntaxNode node)
    {
        foreach (var ancestor in node.Ancestors())
        {
            if (ancestor is GlobalStatementSyntax)
            {
                return true;
            }

            if (ancestor is not MethodDeclarationSyntax method)
            {
                continue;
            }

            var name = method.Identifier.ValueText;
            return (string.Equals(name, "Main", StringComparison.Ordinal)
                    && method.Modifiers.Any(SyntaxKind.StaticKeyword))
                   || string.Equals(name, "Dispose", StringComparison.Ordinal);
        }

        return false;
    }

    private static bool IsInTaskReturningFunction(
        SyntaxNode node,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        if (FindFunction(node) is AnonymousFunctionExpressionSyntax anonymous
            && AnonymousFunctions.HasAsyncModifier(anonymous))
        {
            return false;
        }

        var returnType = model.GetEnclosingSymbol(node.SpanStart, cancellationToken) switch
        {
            IMethodSymbol method => method.ReturnType,
            IPropertySymbol property => property.Type,
            _ => null,
        };

        return returnType is INamedTypeSymbol named && TaskTypes.IsTaskOrValueTask(named);
    }

    private static SyntaxNode? FindFunction(SyntaxNode node)
    {
        return node.Ancestors().FirstOrDefault(static ancestor => ancestor
            is AnonymousFunctionExpressionSyntax
            or LocalFunctionStatementSyntax
            or BaseMethodDeclarationSyntax
            or AccessorDeclarationSyntax
            or BasePropertyDeclarationSyntax);
    }

    private static bool IsProvenComplete(
        BlockingKind kind,
        InvocationExpressionSyntax invocation,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        return kind switch
        {
            BlockingKind.None => false,
            BlockingKind.Wait => ThreadingInvocationSyntax.GetReceiver(invocation) is { } receiver
                                 && IsExpressionProvenComplete(receiver, invocation, model, cancellationToken),
            BlockingKind.WaitMany => AreAllArgumentsProvenComplete(invocation, model, cancellationToken),
            BlockingKind.ConfiguredResult => false,
            _ => false,
        };
    }

    private static bool AreAllArgumentsProvenComplete(
        InvocationExpressionSyntax invocation,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        var arguments = invocation.ArgumentList.Arguments;
        return arguments.Count > 0
               && arguments.All(argument => IsExpressionProvenComplete(
                   ExpressionUnwrapper.Parentheses(argument.Expression),
                   invocation,
                   model,
                   cancellationToken));
    }

    private static bool IsExpressionProvenComplete(
        ExpressionSyntax expression,
        InvocationExpressionSyntax invocation,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        if (expression is not IdentifierNameSyntax)
        {
            return false;
        }

        var symbol = model.GetSymbolInfo(expression, cancellationToken).Symbol;
        if (symbol is not (ILocalSymbol or IParameterSymbol))
        {
            return false;
        }

        return IsContinuationParameter(symbol, model, cancellationToken)
               || HasCompletionGuard(symbol, invocation, model, cancellationToken)
               || (!HasWrites(symbol, invocation, model, cancellationToken)
                   && IsAwaitedBefore(symbol, invocation, model, cancellationToken));
    }

    private static bool IsContinuationParameter(ISymbol symbol, SemanticModel model, CancellationToken cancellationToken)
    {
        if (symbol is not IParameterSymbol { Ordinal: 0, ContainingSymbol: IMethodSymbol { MethodKind: MethodKind.AnonymousFunction } }
            || symbol.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(cancellationToken) is not { } declaration)
        {
            return false;
        }

        var lambda = declaration.AncestorsAndSelf().OfType<AnonymousFunctionExpressionSyntax>().FirstOrDefault();
        if (lambda?.Parent is not ArgumentSyntax { Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax call } })
        {
            return false;
        }

        return model.GetSymbolInfo(call, cancellationToken).Symbol is IMethodSymbol method
               && string.Equals(method.Name, "ContinueWith", StringComparison.Ordinal)
               && IsTask(method.ContainingType);
    }

    private static bool HasCompletionGuard(
        ISymbol symbol,
        SyntaxNode node,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        var child = node;
        for (var ancestor = node.Parent; ancestor is not null; child = ancestor, ancestor = ancestor.Parent)
        {
            if (ancestor is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax)
            {
                return false;
            }

            if (ancestor is not IfStatementSyntax ifStatement)
            {
                continue;
            }

            if (child == ifStatement.Statement
                && IsCompletionCheck(ifStatement.Condition, symbol, negated: false, model, cancellationToken))
            {
                return true;
            }

            if (child == ifStatement.Else
                && IsCompletionCheck(ifStatement.Condition, symbol, negated: true, model, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsCompletionCheck(
        ExpressionSyntax condition,
        ISymbol symbol,
        bool negated,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        var inner = ExpressionUnwrapper.Parentheses(condition);
        if (negated)
        {
            if (inner is not PrefixUnaryExpressionSyntax negation || !negation.IsKind(SyntaxKind.LogicalNotExpression))
            {
                return false;
            }

            inner = ExpressionUnwrapper.Parentheses(negation.Operand);
        }

        return inner is MemberAccessExpressionSyntax access
               && IsCompletionPropertyName(access.Name.Identifier.ValueText)
               && BindsTo(access.Expression, symbol, model, cancellationToken);
    }

    private static bool IsCompletionPropertyName(string name)
    {
        return name switch
        {
            "IsCompleted" or "IsCompletedSuccessfully" or "IsFaulted" or "IsCanceled" => true,
            _ => false,
        };
    }

    private static bool HasWrites(
        ISymbol symbol,
        SyntaxNode node,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        var scope = node.Ancestors().OfType<MemberDeclarationSyntax>().FirstOrDefault()
                    ?? node.SyntaxTree.GetRoot(cancellationToken);

        foreach (var identifier in scope.DescendantNodes().OfType<IdentifierNameSyntax>())
        {
            if (string.Equals(identifier.Identifier.ValueText, symbol.Name, StringComparison.Ordinal)
                && SyntaxWriteChecks.IsWriteTarget(identifier)
                && BindsTo(identifier, symbol, model, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsAwaitedBefore(
        ISymbol symbol,
        SyntaxNode node,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        var function = FindFunction(node) ?? node.SyntaxTree.GetRoot(cancellationToken);

        foreach (var awaitExpression in function.DescendantNodes().OfType<AwaitExpressionSyntax>())
        {
            if (awaitExpression.SpanStart >= node.SpanStart
                || SyntaxBoundary.IsInsideNestedFunction(awaitExpression, function))
            {
                continue;
            }

            if (AwaitCompletes(awaitExpression.Expression, symbol, model, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    private static bool AwaitCompletes(
        ExpressionSyntax operand,
        ISymbol symbol,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        var current = ExpressionUnwrapper.Parentheses(operand);
        while (current is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax configure }
               && string.Equals(configure.Name.Identifier.ValueText, "ConfigureAwait", StringComparison.Ordinal))
        {
            current = ExpressionUnwrapper.Parentheses(configure.Expression);
        }

        if (BindsTo(current, symbol, model, cancellationToken))
        {
            return true;
        }

        if (current is not InvocationExpressionSyntax call
            || model.GetSymbolInfo(call, cancellationToken).Symbol is not IMethodSymbol { Name: "WhenAll" } whenAll
            || !IsTask(whenAll.ContainingType))
        {
            return false;
        }

        return call.ArgumentList.DescendantNodes()
            .OfType<IdentifierNameSyntax>()
            .Any(identifier => BindsTo(identifier, symbol, model, cancellationToken));
    }

    private static bool BindsTo(
        ExpressionSyntax expression,
        ISymbol symbol,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        return expression is IdentifierNameSyntax
               && SymbolEqualityComparer.Default.Equals(
                   model.GetSymbolInfo(expression, cancellationToken).Symbol,
                   symbol);
    }
}
