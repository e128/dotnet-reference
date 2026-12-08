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
///     E128303: Flags an await or a return of a task that this function did not start. E128 equivalent
///     of Microsoft.VisualStudio.Threading.Analyzers VSTHRD003, narrowed to symbol shapes that are
///     safe to prove. A field, a property, or a member of a field, property, parameter, or type name
///     reports when the function does not assign it first. A parameter reports in a return of a
///     task-returning function. A parameter or captured local reports inside a delegate passed to
///     <c lang="csharp">JoinableTaskFactory.Run</c> or <c lang="csharp">RunAsync</c>. Completed
///     tasks stay silent: the framework factories, a read-only member initialized from one, and a
///     member marked <c lang="csharp">[CompletedTask]</c>.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ForeignTaskAwaitAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128303";

    private const string FactoryMetadataName = "Microsoft.VisualStudio.Threading.JoinableTaskFactory";
    private const string ThreadingNamespace = "Microsoft.VisualStudio.Threading";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Avoid awaiting foreign Tasks",
        "The task '{0}' did not start in this function. Awaiting or returning it can deadlock when a caller blocks the main thread.",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "Awaiting a task that another context started does not join that work. When the awaiting code blocks " +
        "the main thread and the task needs it, the program deadlocks. Start the task inside " +
        "JoinableTaskFactory.RunAsync, keep the JoinableTask, and await it later.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    private enum ContextKind
    {
        TaskReturning = 0,
        JoinableTaskDelegate = 1,
    }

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
            var factories = MetadataTypes.Find(start.Compilation, FactoryMetadataName);

            if (factories.IsEmpty)
            {
                return;
            }

            start.RegisterSyntaxNodeAction(
                nodeContext => Analyze(nodeContext, factories),
                SyntaxKind.AwaitExpression,
                SyntaxKind.ReturnStatement,
                SyntaxKind.ArrowExpressionClause,
                SyntaxKind.SimpleLambdaExpression,
                SyntaxKind.ParenthesizedLambdaExpression);
        });
    }

    private static void Analyze(SyntaxNodeAnalysisContext context, ImmutableArray<INamedTypeSymbol> factories)
    {
        if (GetOperand(context.Node, context.SemanticModel, context.CancellationToken, out var isReturnSite) is not { } operand)
        {
            return;
        }

        var model = context.SemanticModel;
        var cancellationToken = context.CancellationToken;

        if (model.GetTypeInfo(operand, cancellationToken).Type is not INamedTypeSymbol type
            || !TaskTypes.IsTaskOrValueTask(type))
        {
            return;
        }

        var function = FindFunction(context.Node);
        if (!TryGetContext(function, context.Node, factories, model, cancellationToken, out var kind))
        {
            return;
        }

        if (Classify(operand, kind, isReturnSite, function, model, cancellationToken) is not { } foreign)
        {
            return;
        }

        if (IsExemptMember(foreign.Member, model, cancellationToken)
            || HasWriteBefore(function, operand, foreign, model, cancellationToken))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, operand.GetLocation(), operand.ToString()));
    }

    private static ExpressionSyntax? GetOperand(
        SyntaxNode node,
        SemanticModel model,
        CancellationToken cancellationToken,
        out bool isReturnSite)
    {
        isReturnSite = true;
        ExpressionSyntax? expression;

        switch (node)
        {
            case AwaitExpressionSyntax awaitExpression:
                isReturnSite = false;
                return UnwrapConfigureAwait(awaitExpression.Expression, model, cancellationToken);

            case ReturnStatementSyntax returnStatement:
                expression = returnStatement.Expression;
                break;

            case ArrowExpressionClauseSyntax
            {
                Parent: MethodDeclarationSyntax or LocalFunctionStatementSyntax or PropertyDeclarationSyntax
                    or IndexerDeclarationSyntax or AccessorDeclarationSyntax
            } clause:
                expression = clause.Expression;
                break;

            case SimpleLambdaExpressionSyntax lambda:
                expression = lambda.ExpressionBody;
                break;

            case ParenthesizedLambdaExpressionSyntax lambda:
                expression = lambda.ExpressionBody;
                break;

            default:
                return null;
        }

        if (expression is null)
        {
            return null;
        }

        var unwrapped = ExpressionUnwrapper.Parentheses(expression);
        return unwrapped is AwaitExpressionSyntax ? null : unwrapped;
    }

    private static ExpressionSyntax UnwrapConfigureAwait(
        ExpressionSyntax operand,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        var current = ExpressionUnwrapper.Parentheses(operand);
        while (current is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax access } call
               && string.Equals(access.Name.Identifier.ValueText, "ConfigureAwait", StringComparison.Ordinal)
               && model.GetSymbolInfo(call, cancellationToken).Symbol is IMethodSymbol method
               && TaskTypes.IsTaskOrValueTask(method.ContainingType))
        {
            current = ExpressionUnwrapper.Parentheses(access.Expression);
        }

        return current;
    }

    private static SyntaxNode? FindFunction(SyntaxNode node)
    {
        return node.AncestorsAndSelf().FirstOrDefault(static ancestor => ancestor
            is AnonymousFunctionExpressionSyntax
            or LocalFunctionStatementSyntax
            or BaseMethodDeclarationSyntax
            or AccessorDeclarationSyntax
            or BasePropertyDeclarationSyntax);
    }

    private static bool TryGetContext(
        SyntaxNode? function,
        SyntaxNode node,
        ImmutableArray<INamedTypeSymbol> factories,
        SemanticModel model,
        CancellationToken cancellationToken,
        out ContextKind kind)
    {
        if (function is AnonymousFunctionExpressionSyntax lambda)
        {
            kind = ContextKind.JoinableTaskDelegate;
            return IsJoinableTaskDelegate(lambda, factories, model, cancellationToken);
        }

        kind = ContextKind.TaskReturning;
        var symbol = function is null
            ? model.GetEnclosingSymbol(node.SpanStart, cancellationToken)
            : model.GetDeclaredSymbol(function, cancellationToken);

        var returnType = symbol switch
        {
            IMethodSymbol method => method.ReturnType,
            IPropertySymbol property => property.Type,
            _ => null,
        };

        return returnType is INamedTypeSymbol named && TaskTypes.IsTaskOrValueTask(named);
    }

    private static bool IsJoinableTaskDelegate(
        AnonymousFunctionExpressionSyntax lambda,
        ImmutableArray<INamedTypeSymbol> factories,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        if (lambda.Parent is not ArgumentSyntax { Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax call } }
            || ThreadingInvocationSyntax.GetNameNode(call) is not { Identifier.ValueText: var name }
            || name is not ("Run" or "RunAsync"))
        {
            return false;
        }

        return model.GetSymbolInfo(call, cancellationToken).Symbol is IMethodSymbol method
               && MetadataTypes.Contains(factories, method.ContainingType);
    }

    private static ForeignOperand? Classify(
        ExpressionSyntax operand,
        ContextKind kind,
        bool isReturnSite,
        SyntaxNode? function,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        switch (operand)
        {
            case IdentifierNameSyntax identifier:
                return model.GetSymbolInfo(identifier, cancellationToken).Symbol is { } symbol
                       && IsForeignSymbol(symbol, kind, isReturnSite, function)
                    ? new ForeignOperand(symbol, null)
                    : null;

            case MemberAccessExpressionSyntax access when access.IsKind(SyntaxKind.SimpleMemberAccessExpression):
                var member = model.GetSymbolInfo(access, cancellationToken).Symbol;
                if (member is not (IFieldSymbol { IsConst: false } or IPropertySymbol { IsIndexer: false }))
                {
                    return null;
                }

                return TryGetForeignReceiver(ExpressionUnwrapper.Parentheses(access.Expression), model, cancellationToken, out var receiver)
                    ? new ForeignOperand(member, receiver)
                    : null;

            default:
                return null;
        }
    }

    private static bool IsForeignSymbol(ISymbol symbol, ContextKind kind, bool isReturnSite, SyntaxNode? function)
    {
        return symbol switch
        {
            IFieldSymbol { IsConst: false } => true,
            IPropertySymbol { IsIndexer: false } => true,
            IParameterSymbol parameter => kind is ContextKind.JoinableTaskDelegate
                ? IsDeclaredOutside(parameter, function)
                : isReturnSite,
            ILocalSymbol local => kind is ContextKind.JoinableTaskDelegate && IsDeclaredOutside(local, function),
            _ => false,
        };
    }

    private static bool IsDeclaredOutside(ISymbol symbol, SyntaxNode? function)
    {
        if (function is null || symbol.DeclaringSyntaxReferences.FirstOrDefault() is not { } declaration)
        {
            return false;
        }

        return declaration.SyntaxTree != function.SyntaxTree || !function.Span.Contains(declaration.Span);
    }

    private static bool TryGetForeignReceiver(
        ExpressionSyntax receiver,
        SemanticModel model,
        CancellationToken cancellationToken,
        out ISymbol? receiverSymbol)
    {
        receiverSymbol = null;

        if (receiver is ThisExpressionSyntax or BaseExpressionSyntax)
        {
            return true;
        }

        if (receiver is not (IdentifierNameSyntax or MemberAccessExpressionSyntax))
        {
            return false;
        }

        var symbol = model.GetSymbolInfo(receiver, cancellationToken).Symbol;
        switch (symbol)
        {
            case INamedTypeSymbol:
                return true;

            case IFieldSymbol or IPropertySymbol { IsIndexer: false } or IParameterSymbol:
                receiverSymbol = symbol;
                return true;

            default:
                return false;
        }
    }

    private static bool IsExemptMember(ISymbol member, SemanticModel model, CancellationToken cancellationToken)
    {
        if (member is not (IFieldSymbol or IPropertySymbol))
        {
            return false;
        }

        return IsDeclaredOnTaskType(member)
               || HasCompletedTaskAttribute(member)
               || IsReadOnlyCompletedTaskMember(member, model, cancellationToken);
    }

    private static bool IsDeclaredOnTaskType(ISymbol member)
    {
        return member.ContainingType is { } owner && TaskTypes.IsTaskOrValueTask(owner);
    }

    private static bool HasCompletedTaskAttribute(ISymbol member)
    {
        return member.GetAttributes().Any(static attribute => attribute.AttributeClass is { } attributeClass
            && string.Equals(attributeClass.Name, "CompletedTaskAttribute", StringComparison.Ordinal)
            && Namespaces.Equals(attributeClass.ContainingNamespace, ThreadingNamespace));
    }

    private static bool IsReadOnlyCompletedTaskMember(ISymbol member, SemanticModel model, CancellationToken cancellationToken)
    {
        var isReadOnly = member is IFieldSymbol { IsReadOnly: true } or IPropertySymbol { SetMethod: null };
        if (!isReadOnly
            || member.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(cancellationToken) is not { } declaration
            || declaration.SyntaxTree != model.SyntaxTree
            || GetInitializerValue(declaration) is not { } initializer)
        {
            return false;
        }

        return IsCompletedTaskSymbol(model.GetSymbolInfo(ExpressionUnwrapper.Parentheses(initializer), cancellationToken).Symbol);
    }

    private static bool IsCompletedTaskSymbol(ISymbol? symbol)
    {
        return symbol switch
        {
            IMethodSymbol { Name: "FromResult" or "FromCanceled" or "FromException" } method =>
                TaskTypes.IsTaskOrValueTask(method.ContainingType),
            IPropertySymbol { Name: "CompletedTask" } property => TaskTypes.IsTaskOrValueTask(property.ContainingType),
            _ => false,
        };
    }

    private static ExpressionSyntax? GetInitializerValue(SyntaxNode declaration)
    {
        return declaration switch
        {
            VariableDeclaratorSyntax { Initializer.Value: { } value } => value,
            PropertyDeclarationSyntax { Initializer.Value: { } value } => value,
            _ => null,
        };
    }

    private static bool HasWriteBefore(
        SyntaxNode? function,
        ExpressionSyntax operand,
        ForeignOperand foreign,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        var scope = function ?? operand.SyntaxTree.GetRoot(cancellationToken);

        foreach (var identifier in scope.DescendantNodes().OfType<IdentifierNameSyntax>())
        {
            if (identifier.SpanStart < operand.SpanStart && IsWriteOfForeign(identifier, foreign, model, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsWriteOfForeign(
        IdentifierNameSyntax identifier,
        ForeignOperand foreign,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        var text = identifier.Identifier.ValueText;
        var isMember = string.Equals(text, foreign.Member.Name, StringComparison.Ordinal);
        var isReceiver = foreign.Receiver is { } receiver && string.Equals(text, receiver.Name, StringComparison.Ordinal);
        if (!isMember && !isReceiver)
        {
            return false;
        }

        ExpressionSyntax written = identifier.Parent is MemberAccessExpressionSyntax access && access.Name == identifier
            ? access
            : identifier;
        if (!SyntaxWriteChecks.IsWriteTarget(written))
        {
            return false;
        }

        var target = model.GetSymbolInfo(identifier, cancellationToken).Symbol;
        return target is not null
               && (SymbolEqualityComparer.Default.Equals(target, foreign.Member)
                   || SymbolEqualityComparer.Default.Equals(target, foreign.Receiver));
    }

    private sealed class ForeignOperand
    {
        internal ForeignOperand(ISymbol member, ISymbol? receiver)
        {
            Member = member;
            Receiver = receiver;
        }

        internal ISymbol Member { get; }

        internal ISymbol? Receiver { get; }
    }
}
