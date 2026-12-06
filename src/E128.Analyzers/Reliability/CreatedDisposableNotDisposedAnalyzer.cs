using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using E128.Analyzers.Testing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128286: Flags a local that creates a disposable and that no dispose call, return,
///     argument, field assignment, or capture reaches. The resource leaks. Ported from
///     IDisposableAnalyzers IDISP001.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CreatedDisposableNotDisposedAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128286";

    private const string DisposableTypeName = "System.IDisposable";

    private const string AsyncDisposableTypeName = "System.IAsyncDisposable";

    private const string DisposeMethodName = "Dispose";

    private const string DisposeAsyncMethodName = "DisposeAsync";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Created disposable is never disposed",
        "The created disposable is never disposed. Dispose it, or pass it to an owner.",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "A local creation that no dispose call, return, argument, field, or capture reaches leaks its resource. Ported from IDisposableAnalyzers IDISP001.");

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
        var serviceProvider = context.Compilation.GetTypeByMetadataName("System.IServiceProvider");

        if (disposable is null && asyncDisposable is null)
        {
            return;
        }

        context.RegisterSyntaxNodeAction(
            nodeContext => AnalyzeDeclarator(nodeContext, disposable, asyncDisposable, serviceProvider),
            SyntaxKind.VariableDeclarator);
    }

    private static void AnalyzeDeclarator(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol? disposable,
        INamedTypeSymbol? asyncDisposable,
        INamedTypeSymbol? serviceProvider)
    {
        var declarator = (VariableDeclaratorSyntax)context.Node;

        if (FindCreatedLocal(declarator, context, disposable, asyncDisposable, serviceProvider) is not { } created
            || declarator.Ancestors().FirstOrDefault(IsScope) is not { } scope
            || HasOwnershipTransfer(created.Local, declarator, scope, context))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, created.Initializer.GetLocation()));
    }

    private static (ILocalSymbol Local, ExpressionSyntax Initializer)? FindCreatedLocal(
        VariableDeclaratorSyntax declarator,
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol? disposable,
        INamedTypeSymbol? asyncDisposable,
        INamedTypeSymbol? serviceProvider)
    {
        if (declarator.Parent is not VariableDeclarationSyntax { Parent: LocalDeclarationStatementSyntax localDeclaration }
            || localDeclaration.UsingKeyword.IsKind(SyntaxKind.UsingKeyword)
            || declarator.Initializer?.Value is not { } initializer
            || !IsCreation(initializer)
            || IsServiceResolution(initializer, context.SemanticModel, serviceProvider, context.CancellationToken)
            || context.SemanticModel.GetDeclaredSymbol(declarator, context.CancellationToken)
            is not ILocalSymbol local
            || !IsDisposable(local.Type, disposable, asyncDisposable))
        {
            return null;
        }

        return (local, initializer);
    }

    private static bool IsScope(SyntaxNode node)
    {
        return node is BaseMethodDeclarationSyntax
            or LocalFunctionStatementSyntax
            or AccessorDeclarationSyntax
            or AnonymousFunctionExpressionSyntax;
    }

    private static bool IsCreation(ExpressionSyntax expression)
    {
        var current = Unwrap(expression);

        return current is ObjectCreationExpressionSyntax
            or ImplicitObjectCreationExpressionSyntax
            or InvocationExpressionSyntax;
    }

    private static bool IsServiceResolution(
        ExpressionSyntax expression,
        SemanticModel model,
        INamedTypeSymbol? serviceProvider,
        CancellationToken cancellationToken)
    {
        if (serviceProvider is null
            || Unwrap(expression) is not InvocationExpressionSyntax invocation
            || invocation.Expression is not MemberAccessExpressionSyntax member
            || !IsServiceMethodName(member.Name.Identifier.ValueText))
        {
            return false;
        }

        return model.GetTypeInfo(member.Expression, cancellationToken).Type is { } receiverType
               && Implements(receiverType, serviceProvider);
    }

    private static bool IsServiceMethodName(string name)
    {
        return string.Equals(name, "GetService", StringComparison.Ordinal)
               || string.Equals(name, "GetRequiredService", StringComparison.Ordinal)
               || string.Equals(name, "GetKeyedService", StringComparison.Ordinal)
               || string.Equals(name, "GetRequiredKeyedService", StringComparison.Ordinal);
    }

    private static bool HasOwnershipTransfer(
        ILocalSymbol local,
        VariableDeclaratorSyntax declarator,
        SyntaxNode scope,
        SyntaxNodeAnalysisContext context)
    {
        foreach (var identifier in scope.DescendantNodes().OfType<IdentifierNameSyntax>())
        {
            if (identifier.Span == declarator.Identifier.Span
                || context.SemanticModel.GetSymbolInfo(identifier, context.CancellationToken).Symbol
                is not { } symbol
                || !SymbolEqualityComparer.Default.Equals(symbol, local))
            {
                continue;
            }

            if (IsCaptured(identifier, scope) || TransfersOwnership(identifier))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsCaptured(IdentifierNameSyntax identifier, SyntaxNode scope)
    {
        foreach (var ancestor in identifier.Ancestors())
        {
            if (ancestor == scope)
            {
                return false;
            }

            if (ancestor is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax)
            {
                return true;
            }
        }

        return false;
    }

    private static bool TransfersOwnership(ExpressionSyntax expression)
    {
        var current = WalkOut(expression);

        if (IsSimpleTransfer(current) || IsUsingExpression(current))
        {
            return true;
        }

        if (current.Parent is AssignmentExpressionSyntax assignment && assignment.Right == current)
        {
            return !IsDiscard(assignment.Left);
        }

        if (current.Parent is MemberAccessExpressionSyntax member && member.Expression == current)
        {
            return IsDisposeMember(member);
        }

        return current.Parent is ConditionalAccessExpressionSyntax conditional
               && conditional.Expression == current
               && IsDisposeCall(conditional.WhenNotNull);
    }

    private static bool IsSimpleTransfer(ExpressionSyntax expression)
    {
        return expression.Parent is ArgumentSyntax
            or ReturnStatementSyntax
            or YieldStatementSyntax
            or UsingStatementSyntax
            or EqualsValueClauseSyntax
            or InitializerExpressionSyntax;
    }

    private static bool IsUsingExpression(ExpressionSyntax expression)
    {
        var current = expression;

        while (true)
        {
            switch (current.Parent)
            {
                case MemberAccessExpressionSyntax member when member.Expression == current:
                    current = member;
                    break;
                case InvocationExpressionSyntax invocation when invocation.Expression == current:
                    current = invocation;
                    break;
                case ConditionalAccessExpressionSyntax conditional when conditional.Expression == current:
                    current = conditional;
                    break;
                case AwaitExpressionSyntax awaitExpression when awaitExpression.Expression == current:
                    current = awaitExpression;
                    break;
                case UsingStatementSyntax:
                    return true;
                case EqualsValueClauseSyntax
                {
                    Parent: VariableDeclaratorSyntax
                    {
                        Parent: VariableDeclarationSyntax
                        {
                            Parent: LocalDeclarationStatementSyntax local
                        }
                    }
                } when local.UsingKeyword.IsKind(SyntaxKind.UsingKeyword):
                    return true;
                default:
                    return false;
            }
        }
    }

    private static bool IsDisposeMember(MemberAccessExpressionSyntax member)
    {
        return member.Parent is InvocationExpressionSyntax invocation && IsDisposeCall(invocation);
    }

    private static ExpressionSyntax WalkOut(ExpressionSyntax expression)
    {
        var current = expression;

        while (current.Parent is ParenthesizedExpressionSyntax or CastExpressionSyntax)
        {
            current = (ExpressionSyntax)current.Parent;
        }

        return current;
    }

    private static bool IsDisposeCall(ExpressionSyntax expression)
    {
        if (expression is not InvocationExpressionSyntax invocation
            || invocation.ArgumentList.Arguments.Count is not 0)
        {
            return false;
        }

        var name = invocation.Expression switch
        {
            MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText,
            MemberBindingExpressionSyntax binding => binding.Name.Identifier.ValueText,
            _ => null
        };

        return string.Equals(name, DisposeMethodName, StringComparison.Ordinal)
               || string.Equals(name, DisposeAsyncMethodName, StringComparison.Ordinal);
    }

    private static bool IsDiscard(ExpressionSyntax expression)
    {
        return expression is IdentifierNameSyntax identifier
               && string.Equals(identifier.Identifier.ValueText, "_", StringComparison.Ordinal);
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

        while (current is AwaitExpressionSyntax awaitExpression)
        {
            current = awaitExpression.Expression;
        }

        return current;
    }
}
