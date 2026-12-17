using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Performance;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ListGetRangeAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128084";

    private const int GetRangeArgumentCount = 2;

    private const string ListMetadataName = "System.Collections.Generic.List`1";
    private const string CollectionsMarshalMetadataName = "System.Runtime.InteropServices.CollectionsMarshal";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Use CollectionsMarshal.AsSpan with Slice instead of List.GetRange",
        "List<T>.GetRange allocates an intermediate list; use CollectionsMarshal.AsSpan(list).Slice(start, count).ToArray()",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true,
        "List<T>.GetRange(start, count) allocates an intermediate List<T>. " +
        "CollectionsMarshal.AsSpan(list).Slice(start, count).ToArray() copies directly from the internal array. " +
        "The rule skips a call whose result stays a List<T>. The fixed code throws ArgumentOutOfRangeException, not ArgumentException, on a bad range.");

    private static readonly DiagnosticDescriptor LoopRule = new(
        DiagnosticId,
        "Use CollectionsMarshal.AsSpan instead of a List indexer loop",
        "The for loop indexes a List<T> and repeats the bounds check per element. Enumerate CollectionsMarshal.AsSpan(list) instead.",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true,
        "CollectionsMarshal.AsSpan returns a span over the internal array with no copy. " +
        "The rule stays silent when the loop mutates the list or can run other code that may resize it, because the span reads stale memory after a resize.");

    private static readonly DiagnosticDescriptor ForeachRule = new(
        DiagnosticId,
        "Use CollectionsMarshal.AsSpan instead of a List foreach",
        "The foreach copies List<T> value-type elements through the enumerator. Enumerate CollectionsMarshal.AsSpan(list) instead.",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true,
        "A List<T> enumerator copies value-type elements through the enumerator. CollectionsMarshal.AsSpan returns a span over the internal array with no copy. " +
        "The rule stays silent when the loop reads or mutates the list or can run other code that may resize it.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule, LoopRule, ForeachRule];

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
            _ = MetadataTypes.TryRegisterForTypes(
                compilationContext,
                [CollectionsMarshalMetadataName, ListMetadataName],
                static (nodeContext, types) => AnalyzeInvocation(nodeContext, types[1]),
                SyntaxKind.InvocationExpression);

            _ = MetadataTypes.TryRegisterForTypes(
                compilationContext,
                [CollectionsMarshalMetadataName, ListMetadataName],
                static (nodeContext, types) => AnalyzeLoop(nodeContext, types[1]),
                SyntaxKind.ForStatement);

            _ = MetadataTypes.TryRegisterForTypes(
                compilationContext,
                [CollectionsMarshalMetadataName, ListMetadataName],
                static (nodeContext, types) => AnalyzeForeach(nodeContext, types[1]),
                SyntaxKind.ForEachStatement);
        });
    }

    private static void AnalyzeForeach(SyntaxNodeAnalysisContext context, ImmutableArray<INamedTypeSymbol> listTypes)
    {
        if (!TryMatchForEach(
                (ForEachStatementSyntax)context.Node,
                context.SemanticModel,
                listTypes,
                context.CancellationToken,
                out _))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(ForeachRule, context.Node.GetLocation()));
    }

    /// <summary>
    ///     Matches a <c lang="csharp">foreach (var item in list)</c> over a
    ///     <c lang="csharp">List&lt;T&gt;</c> with value-type elements and a body that only reads
    ///     the list. The analyzer and the fix provider call this one helper.
    /// </summary>
    internal static bool TryMatchForEach(
        ForEachStatementSyntax loop,
        SemanticModel model,
        ImmutableArray<INamedTypeSymbol> listTypes,
        CancellationToken cancellationToken,
        out ExpressionSyntax? list)
    {
        list = null;
        if (!IsValueTypeList(loop.Expression, model, listTypes, cancellationToken)
            || model.GetSymbolInfo(loop.Expression, cancellationToken).Symbol is not (ILocalSymbol or IParameterSymbol or IFieldSymbol)
            || BodyReferencesList(loop.Statement, loop.Expression, model, cancellationToken)
            || ListLoopGuard.MayRunOtherCode(loop.Statement, model, cancellationToken))
        {
            return false;
        }

        list = loop.Expression;
        return true;
    }

    private static bool IsValueTypeList(
        ExpressionSyntax expression,
        SemanticModel model,
        ImmutableArray<INamedTypeSymbol> listTypes,
        CancellationToken cancellationToken)
    {
        return IsNameChain(expression)
               && model.GetTypeInfo(expression, cancellationToken).Type is INamedTypeSymbol receiver
               && MetadataTypes.ContainsOriginalDefinition(listTypes, receiver)
               && receiver.TypeArguments.Length is 1
               && receiver.TypeArguments[0].IsValueType;
    }

    private static bool BodyReferencesList(
        StatementSyntax body,
        ExpressionSyntax listExpression,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        var listSymbol = model.GetSymbolInfo(listExpression, cancellationToken).Symbol;
        if (listSymbol is null)
        {
            return true;
        }

        foreach (var identifier in body.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>())
        {
            if (SymbolEqualityComparer.Default.Equals(
                    model.GetSymbolInfo(identifier, cancellationToken).Symbol,
                    listSymbol))
            {
                return true;
            }
        }

        return false;
    }

    private static void AnalyzeLoop(SyntaxNodeAnalysisContext context, ImmutableArray<INamedTypeSymbol> listTypes)
    {
        if (!TryMatchIndexerLoop(
                (ForStatementSyntax)context.Node,
                context.SemanticModel,
                listTypes,
                context.CancellationToken,
                out _,
                out _))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(LoopRule, context.Node.GetLocation()));
    }

    /// <summary>
    ///     Matches a <c lang="csharp">for (int i = 0; i &lt; list.Count; i++)</c> loop whose body
    ///     only reads <c lang="csharp">list[i]</c>. The analyzer and the fix provider call this one
    ///     helper.
    /// </summary>
    internal static bool TryMatchIndexerLoop(
        ForStatementSyntax loop,
        SemanticModel model,
        ImmutableArray<INamedTypeSymbol> listTypes,
        CancellationToken cancellationToken,
        out ExpressionSyntax? list,
        out ImmutableArray<ElementAccessExpressionSyntax> reads)
    {
        list = null;
        reads = [];

        if (!TryMatchHeader(loop, model, listTypes, cancellationToken, out var owner, out var declaration)
            || owner is null
            || declaration is null)
        {
            return false;
        }

        var listSymbol = model.GetSymbolInfo(owner, cancellationToken).Symbol;
        var loopVariable = model.GetDeclaredSymbol(declaration.Variables[0], cancellationToken);

        if (listSymbol is not (ILocalSymbol or IParameterSymbol or IFieldSymbol) || loopVariable is null)
        {
            return false;
        }

        if (!TryCollectReads(loop, model, loopVariable, listSymbol, out var builder, cancellationToken))
        {
            return false;
        }

        if (builder.Count is 0)
        {
            return false;
        }

        list = owner;
        reads = builder.ToImmutable();
        return true;
    }

    private static bool TryMatchHeader(
        ForStatementSyntax loop,
        SemanticModel model,
        ImmutableArray<INamedTypeSymbol> listTypes,
        CancellationToken cancellationToken,
        out ExpressionSyntax? owner,
        out VariableDeclarationSyntax? declaration)
    {
        owner = null;
        declaration = null;

        if (loop.Declaration is not { Variables.Count: 1 } variables)
        {
            return false;
        }

        if (!IndexedForLoop.TryMatch(loop, "Count", out _, out var boundOwner, out _) || boundOwner is null)
        {
            return false;
        }

        if (!IsNameChain(boundOwner))
        {
            return false;
        }

        if (!MetadataTypes.ContainsOriginalDefinition(
                listTypes,
                model.GetTypeInfo(boundOwner, cancellationToken).Type))
        {
            return false;
        }

        owner = boundOwner;
        declaration = variables;
        return true;
    }

    private static bool TryCollectReads(
        ForStatementSyntax loop,
        SemanticModel model,
        ISymbol loopVariable,
        ISymbol listSymbol,
        out ImmutableArray<ElementAccessExpressionSyntax>.Builder builder,
        CancellationToken cancellationToken)
    {
        builder = ImmutableArray.CreateBuilder<ElementAccessExpressionSyntax>();

        foreach (var identifier in loop.Statement.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>())
        {
            var symbol = model.GetSymbolInfo(identifier, cancellationToken).Symbol;

            if (SymbolEqualityComparer.Default.Equals(symbol, loopVariable))
            {
                if (!TryAddElementRead(identifier, model, listSymbol, builder, cancellationToken))
                {
                    return false;
                }

                continue;
            }

            if (SymbolEqualityComparer.Default.Equals(symbol, listSymbol) && !IsElementReceiver(identifier))
            {
                return false;
            }
        }

        return !ListLoopGuard.MayRunOtherCode(loop.Statement, model, cancellationToken);
    }

    private static bool TryAddElementRead(
        IdentifierNameSyntax identifier,
        SemanticModel model,
        ISymbol listSymbol,
        ImmutableArray<ElementAccessExpressionSyntax>.Builder builder,
        CancellationToken cancellationToken)
    {
        if (identifier.Parent is not ArgumentSyntax argument
            || argument.Parent?.Parent is not ElementAccessExpressionSyntax element
            || element.ArgumentList.Arguments.Count is not 1
            || element.ArgumentList.Arguments[0].Span != argument.Span
            || IsWrite(element))
        {
            return false;
        }

        if (!SymbolEqualityComparer.Default.Equals(
                model.GetSymbolInfo(element.Expression, cancellationToken).Symbol,
                listSymbol))
        {
            return false;
        }

        builder.Add(element);
        return true;
    }

    private static bool IsElementReceiver(IdentifierNameSyntax identifier)
    {
        return identifier.Parent is ElementAccessExpressionSyntax element
               && element.Expression.Span == identifier.Span;
    }

    private static bool IsNameChain(ExpressionSyntax expression)
    {
        return expression is IdentifierNameSyntax or MemberAccessExpressionSyntax
        {
            Expression: IdentifierNameSyntax or ThisExpressionSyntax or BaseExpressionSyntax
        };
    }

    private static bool IsWrite(ElementAccessExpressionSyntax element)
    {
        return element.Parent switch
        {
            AssignmentExpressionSyntax assignment => assignment.Left.Span == element.Span,
            PrefixUnaryExpressionSyntax prefix => prefix.Operand.Span == element.Span,
            PostfixUnaryExpressionSyntax postfix => postfix.Operand.Span == element.Span,
            ArgumentSyntax argument => argument.RefKindKeyword.IsKind(SyntaxKind.RefKeyword)
                                       || argument.RefKindKeyword.IsKind(SyntaxKind.OutKeyword),
            _ => false
        };
    }

    private static MemberAccessExpressionSyntax? GetRangeAccess(InvocationExpressionSyntax invocation)
    {
        return invocation.Expression is MemberAccessExpressionSyntax memberAccess
               && string.Equals(memberAccess.Name.Identifier.Text, "GetRange", StringComparison.Ordinal)
               && invocation.ArgumentList.Arguments.Count is GetRangeArgumentCount
            ? memberAccess
            : null;
    }

    private static bool IsListMethod(IMethodSymbol methodSymbol, ImmutableArray<INamedTypeSymbol> listTypes)
    {
        return methodSymbol.ContainingType is INamedTypeSymbol { IsGenericType: true } containingType
               && MetadataTypes.ContainsOriginalDefinition(listTypes, containingType);
    }

    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context, ImmutableArray<INamedTypeSymbol> listTypes)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;

        if (GetRangeAccess(invocation) is not { } memberAccess)
        {
            return;
        }

        if (context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol methodSymbol
            || !IsListMethod(methodSymbol, listTypes))
        {
            return;
        }

        var convertedType = context.SemanticModel.GetTypeInfo(invocation, context.CancellationToken).ConvertedType;
        if (convertedType is INamedTypeSymbol converted
            && MetadataTypes.ContainsOriginalDefinition(listTypes, converted))
        {
            return;
        }

        if (context.SemanticModel.GetTypeInfo(memberAccess.Expression, context.CancellationToken).Nullability.FlowState
            is not NullableFlowState.NotNull)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.GetLocation()));
    }
}
