using System;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Performance;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class LinearLookupInLoopAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128066";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Linear lookup inside loop creates O(n²) complexity",
        "'{0}' on '{1}' inside a loop is O(n) per iteration — use a HashSet<T> or Dictionary<K,V> for O(1) lookup",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true);

    private static readonly ImmutableHashSet<string> LinearMethods = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "Contains",
        "Any",
        "IndexOf",
        "Remove",
        "Exists",
        "Find",
        "FindAll",
        "FindIndex");

    private static readonly ImmutableHashSet<string> LinqLambdaMethods = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "Where",
        "Select",
        "SelectMany",
        "Any",
        "All",
        "First",
        "FirstOrDefault",
        "Single",
        "SingleOrDefault",
        "Last",
        "LastOrDefault",
        "Count",
        "Exists",
        "ForEach");

    private static readonly ImmutableHashSet<string> LinearCollectionMetadataNames = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "IList`1",
        "ICollection`1",
        "IReadOnlyList`1",
        "IReadOnlyCollection`1",
        "IEnumerable`1");

    private const string QueryableMetadataName = "System.Linq.IQueryable`1";

    private static readonly ImmutableArray<string> O1MetadataNames =
    [
        "System.Collections.Generic.ISet`1",
        "System.Collections.Generic.IReadOnlySet`1",
        "System.Collections.Generic.IDictionary`2",
        "System.Collections.Generic.IReadOnlyDictionary`2",
        "System.Collections.Frozen.FrozenSet`1",
        "System.Collections.Frozen.FrozenDictionary`2",
        "System.Collections.Immutable.ImmutableHashSet`1",
        "System.Collections.Immutable.ImmutableDictionary`2"
    ];

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterCompilationStartAction(static compilationContext =>
        {
            var o1Types = ResolveO1Types(compilationContext.Compilation);
            var queryableType = compilationContext.Compilation.GetTypeByMetadataName(QueryableMetadataName);

            compilationContext.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeInvocation(nodeContext, o1Types, queryableType),
                SyntaxKind.InvocationExpression);
        });
    }

    private static bool IsQueryable(ITypeSymbol type, INamedTypeSymbol? queryableType)
    {
        return queryableType is not null
               && (SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, queryableType)
                   || type.AllInterfaces.Any(
                       candidate => SymbolEqualityComparer.Default.Equals(candidate.OriginalDefinition, queryableType)));
    }

    private static ImmutableArray<INamedTypeSymbol> ResolveO1Types(Compilation compilation)
    {
        var builder = ImmutableArray.CreateBuilder<INamedTypeSymbol>();
        foreach (var name in O1MetadataNames)
        {
            var type = compilation.GetTypeByMetadataName(name);
            if (type is not null)
            {
                builder.Add(type);
            }
        }

        return builder.ToImmutable();
    }

    private static void AnalyzeInvocation(
        SyntaxNodeAnalysisContext context,
        ImmutableArray<INamedTypeSymbol> o1Types,
        INamedTypeSymbol? queryableType)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;

        if (!TryGetMemberAccess(invocation, out var memberAccess, out var methodName))
        {
            return;
        }

        if (!IsLinearLookupCandidate(invocation, memberAccess, methodName)
            || !ResolvesToMethod(context, invocation))
        {
            return;
        }

        var receiverType = context.SemanticModel.GetTypeInfo(memberAccess.Expression, context.CancellationToken).Type;
        if (receiverType is null)
        {
            return;
        }

        if (IsO1LookupType(receiverType, o1Types))
        {
            return;
        }

        if (IsQueryable(receiverType, queryableType))
        {
            return;
        }

        if (IsSkipView(memberAccess.Expression))
        {
            return;
        }

        if (!IsLinearLookupType(receiverType, methodName))
        {
            return;
        }

        var receiverName = GetReceiverName(memberAccess);
        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            invocation.GetLocation(),
            methodName,
            receiverName));
    }

    private static bool IsLinearLookupCandidate(
        InvocationExpressionSyntax invocation,
        MemberAccessExpressionSyntax memberAccess,
        string methodName)
    {
        return (LinearMethods.Contains(methodName) || IsWhereCountPattern(invocation, memberAccess, methodName))
               && IsInsideLoopOrLinqLambda(invocation)
               && !IsInsideConstantBoundForLoop(invocation);
    }

    /// <summary>
    ///     True when the receiver is a <c lang="csharp">Skip</c> view. The view enumerates the
    ///     underlying collection only up to the skip count plus the early exit, so a call on it
    ///     is not a linear scan of the collection per iteration.
    /// </summary>
    private static bool IsSkipView(ExpressionSyntax receiver)
    {
        return receiver is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax access }
               && string.Equals(access.Name.Identifier.ValueText, "Skip", StringComparison.Ordinal);
    }

    private static bool ResolvesToMethod(SyntaxNodeAnalysisContext context, InvocationExpressionSyntax invocation)
    {
        var symbolInfo = context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken);
        var resolvedSymbol = symbolInfo.Symbol
                             ?? (!symbolInfo.CandidateSymbols.IsEmpty ? symbolInfo.CandidateSymbols[0] : null);

        return resolvedSymbol is IMethodSymbol;
    }

    private static bool TryGetMemberAccess(
        InvocationExpressionSyntax invocation,
        [NotNullWhen(true)] out MemberAccessExpressionSyntax? memberAccess,
        [NotNullWhen(true)] out string? methodName)
    {
        memberAccess = null;
        methodName = null;

        if (invocation.Expression is not MemberAccessExpressionSyntax access)
        {
            return false;
        }

        memberAccess = access;
        methodName = access.Name.Identifier.ValueText;
        return true;
    }

    private static bool IsWhereCountPattern(
        InvocationExpressionSyntax invocation,
        MemberAccessExpressionSyntax memberAccess,
        string methodName)
    {
        return string.Equals(methodName, "Count", StringComparison.Ordinal)
               && !invocation.ArgumentList.Arguments.Any()
               && memberAccess.Expression is InvocationExpressionSyntax innerInvocation
               && innerInvocation.Expression is MemberAccessExpressionSyntax innerAccess
               && string.Equals(innerAccess.Name.Identifier.ValueText, "Where", StringComparison.Ordinal);
    }

    private static bool IsInsideLoopOrLinqLambda(SyntaxNode node)
    {
        for (var current = node.Parent; current is not null; current = current.Parent)
        {
            if (IsLoopStatement(current) || (current is LambdaExpressionSyntax && IsLinqLambdaArgument(current)))
            {
                return true;
            }

            if (IsMemberBoundary(current))
            {
                return false;
            }
        }

        return false;
    }

    private static bool IsLoopStatement(SyntaxNode node)
    {
        return node is ForEachStatementSyntax or ForStatementSyntax or WhileStatementSyntax or DoStatementSyntax;
    }

    private static bool IsMemberBoundary(SyntaxNode node)
    {
        return node is MethodDeclarationSyntax or ConstructorDeclarationSyntax or LocalFunctionStatementSyntax;
    }

    private static bool IsLinqLambdaArgument(SyntaxNode lambda)
    {
        if (lambda.Parent is not ArgumentSyntax { Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax invocation } })
        {
            return false;
        }

        if (invocation.Expression is not MemberAccessExpressionSyntax access)
        {
            return false;
        }

        return LinqLambdaMethods.Contains(access.Name.Identifier.ValueText);
    }

    private static bool IsInsideConstantBoundForLoop(SyntaxNode node)
    {
        for (var current = node.Parent; current is not null; current = current.Parent)
        {
            if (current is ForStatementSyntax forStatement)
            {
                return IsConstantBound(forStatement);
            }

            if (current is ForEachStatementSyntax or WhileStatementSyntax or DoStatementSyntax
                or MethodDeclarationSyntax or ConstructorDeclarationSyntax or LocalFunctionStatementSyntax)
            {
                return false;
            }
        }

        return false;
    }

    private static bool IsConstantBound(ForStatementSyntax forStatement)
    {
        return forStatement.Condition is BinaryExpressionSyntax binary
               && (binary.Right is LiteralExpressionSyntax || binary.Left is LiteralExpressionSyntax);
    }

    private static bool IsO1LookupType(ITypeSymbol type, ImmutableArray<INamedTypeSymbol> o1Types)
    {
        foreach (var o1 in o1Types)
        {
            if (SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, o1))
            {
                return true;
            }

            foreach (var iface in type.AllInterfaces)
            {
                if (SymbolEqualityComparer.Default.Equals(iface.OriginalDefinition, o1))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool IsLinearLookupType(ITypeSymbol type, string methodName)
    {
        if (type.SpecialType is SpecialType.System_String)
        {
            return false;
        }

        if (type.TypeKind is TypeKind.Array)
        {
            return string.Equals(methodName, "Contains", StringComparison.Ordinal)
                   || string.Equals(methodName, "Any", StringComparison.Ordinal);
        }

        foreach (var iface in type.AllInterfaces)
        {
            if (LinearCollectionMetadataNames.Contains(iface.OriginalDefinition.MetadataName))
            {
                return true;
            }
        }

        return LinearCollectionMetadataNames.Contains(type.OriginalDefinition.MetadataName);
    }

    private static string GetReceiverName(MemberAccessExpressionSyntax memberAccess)
    {
        return memberAccess.Expression switch
        {
            IdentifierNameSyntax id => id.Identifier.ValueText,
            MemberAccessExpressionSyntax inner => inner.Name.Identifier.ValueText,
            _ => memberAccess.Expression.ToString()
        };
    }
}
