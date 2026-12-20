using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Security;

/// <summary>
///     E128227: Reports an <c lang="csharp">HttpContent</c> or <c lang="csharp">HttpClient</c>
///     body read with no size bound. <c lang="csharp">ReadAsStringAsync</c>,
///     <c lang="csharp">ReadAsByteArrayAsync</c>, <c lang="csharp">GetStringAsync</c>, and
///     <c lang="csharp">GetByteArrayAsync</c> buffer the whole body in memory, so an untrusted
///     server can exhaust the heap.
/// </summary>
/// <remarks>
///     The rule resolves symbols instead of matching names. A bound must precede the read and
///     dominate it. For an <c lang="csharp">HttpContent</c> read, a bound is a resolved
///     <c lang="csharp">HttpContent.LoadIntoBufferAsync</c> cap overload, with or without a
///     trailing <c lang="csharp">CancellationToken</c>, or a null-safe
///     <c lang="csharp">ContentLength</c> comparison on the same content chain. A plain
///     greater-than guard does not bound the read, because <c lang="csharp">ContentLength</c> is
///     <c lang="csharp">null</c> for a chunked response and the guard passes through. A
///     <c lang="csharp">MaxResponseContentBufferSize</c> setting does not bound a direct content
///     read, because it caps client buffering only. For an <c lang="csharp">HttpClient</c> read,
///     a bound is a <c lang="csharp">MaxResponseContentBufferSize</c> write on the same client
///     chain in the read scope, as a statement or as an object initializer on a local client. An
///     in-memory content type needs no bound, because its size is already known. The fix inserts
///     the bound the rule names: the cap comes from the e128_http_body_max_bytes option, so an
///     oversized body throws instead of exhausting the heap. The fix covers
///     <c lang="csharp">HttpContent</c> reads only.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class HttpBodyReadWithoutSizeBoundAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128227";

    private const string HttpContentTypeName = "System.Net.Http.HttpContent";

    private const string HttpClientTypeName = "System.Net.Http.HttpClient";

    private const string ClientCapPropertyName = "MaxResponseContentBufferSize";

    private const string HttpContentHeadersTypeName = "System.Net.Http.Headers.HttpContentHeaders";

    private const string ByteArrayContentTypeName = "System.Net.Http.ByteArrayContent";

    private const string ReadOnlyMemoryContentTypeName = "System.Net.Http.ReadOnlyMemoryContent";

    private const string JsonContentTypeName = "System.Net.Http.Json.JsonContent";

    private const string CappedBufferLoadName = "LoadIntoBufferAsync";

    private const string CancellationTokenTypeName = "System.Threading.CancellationToken";

    private const string ContentLengthName = "ContentLength";

    private const int MaxCapOverloadParameterCount = 2;

    private static readonly ImmutableHashSet<string> ReadMethodNames = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "ReadAsStringAsync",
        "ReadAsByteArrayAsync");

    private static readonly ImmutableHashSet<string> ClientReadMethodNames = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "GetStringAsync",
        "GetByteArrayAsync");

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "HTTP body read without a size bound",
        "'{0}' buffers the whole body with no size bound. Cap the body before the read with LoadIntoBufferAsync, a null-safe ContentLength check, or MaxResponseContentBufferSize.",
        "E128-Security",
        DiagnosticSeverity.Warning,
        true);

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    /// <summary>
    ///     True when <paramref name="name" /> is an <c lang="csharp">HttpContent</c> read the rule
    ///     reports and the code fix can bound.
    /// </summary>
    internal static bool IsContentReadName(string name)
    {
        return ReadMethodNames.Contains(name);
    }

    /// <inheritdoc />
    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterCompilationStartAction(static startContext =>
        {
            var httpContent = startContext.Compilation.GetTypeByMetadataName(HttpContentTypeName);
            var httpClient = startContext.Compilation.GetTypeByMetadataName(HttpClientTypeName);
            if (httpContent is null && httpClient is null)
            {
                return;
            }

            var cancellationTokenType = startContext.Compilation.GetTypeByMetadataName(CancellationTokenTypeName);
            if (httpContent is not null)
            {
                RegisterContentReads(startContext, httpContent, cancellationTokenType);
            }

            if (httpClient is null)
            {
                return;
            }

            RegisterClientReads(startContext, httpClient);
        });
    }

    private static void RegisterContentReads(
        CompilationStartAnalysisContext startContext,
        INamedTypeSymbol httpContent,
        INamedTypeSymbol? cancellationTokenType)
    {
        INamedTypeSymbol?[] inMemoryContents =
        [
            startContext.Compilation.GetTypeByMetadataName(ByteArrayContentTypeName),
            startContext.Compilation.GetTypeByMetadataName(ReadOnlyMemoryContentTypeName),
            startContext.Compilation.GetTypeByMetadataName(JsonContentTypeName)
        ];

        var httpContentHeaders = startContext.Compilation.GetTypeByMetadataName(HttpContentHeadersTypeName);
        var contentLength = GetContentLengthProperty(httpContentHeaders);
        startContext.RegisterSyntaxNodeAction(
            nodeContext => AnalyzeRead(
                nodeContext,
                httpContent,
                contentLength,
                cancellationTokenType,
                inMemoryContents),
            SyntaxKind.InvocationExpression);
    }

    private static void RegisterClientReads(CompilationStartAnalysisContext startContext, INamedTypeSymbol httpClient)
    {
        var clientCap = GetClientCapProperty(httpClient);
        startContext.RegisterSyntaxNodeAction(
            nodeContext => AnalyzeClientRead(nodeContext, httpClient, clientCap),
            SyntaxKind.InvocationExpression);
    }

    private static void AnalyzeRead(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol httpContent,
        IPropertySymbol? contentLength,
        INamedTypeSymbol? cancellationTokenType,
        INamedTypeSymbol?[] inMemoryContents)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (invocation.Expression is not MemberAccessExpressionSyntax access
            || !IsContentReadName(access.Name.Identifier.ValueText))
        {
            return;
        }

        var model = context.SemanticModel;
        var cancellationToken = context.CancellationToken;

        if (model.GetSymbolInfo(invocation, cancellationToken).Symbol is not IMethodSymbol method
            || !TypeSymbols.DerivesFrom(method.ContainingType, httpContent))
        {
            return;
        }

        var receiverType = model.GetTypeInfo(access.Expression, cancellationToken).Type;
        if (IsInMemoryContent(receiverType, inMemoryContents)
            || HasSizeBound(invocation, model, httpContent, contentLength, cancellationTokenType, cancellationToken))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.GetLocation(), method.Name));
    }

    private static void AnalyzeClientRead(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol httpClient,
        IPropertySymbol? clientCap)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (invocation.Expression is not MemberAccessExpressionSyntax access
            || !ClientReadMethodNames.Contains(access.Name.Identifier.ValueText))
        {
            return;
        }

        var model = context.SemanticModel;
        var cancellationToken = context.CancellationToken;

        if (model.GetSymbolInfo(invocation, cancellationToken).Symbol is not IMethodSymbol method
            || !TypeSymbols.DerivesFrom(method.ContainingType, httpClient)
            || HasClientSizeBound(invocation, model, httpClient, clientCap, cancellationToken))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.GetLocation(), method.Name));
    }

    private static bool IsInMemoryContent(ITypeSymbol? type, INamedTypeSymbol?[] inMemoryContents)
    {
        foreach (var content in inMemoryContents)
        {
            if (TypeSymbols.DerivesFrom(type, content))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     True when a <c lang="csharp">MaxResponseContentBufferSize</c> write on the same client
    ///     chain precedes the read and dominates it. The write is either an assignment statement
    ///     or an object initializer on a local client declared in the read scope.
    /// </summary>
    private static bool HasClientSizeBound(
        InvocationExpressionSyntax read,
        SemanticModel model,
        INamedTypeSymbol httpClient,
        IPropertySymbol? clientCap,
        CancellationToken cancellationToken)
    {
        if (clientCap is null)
        {
            return false;
        }

        var scope = BlockScope.GetScope(read);
        var readRoot = HttpContentChain.ReadReceiver(read.Expression);
        if (scope is null || readRoot.Length is 0)
        {
            return false;
        }

        return HasClientCapAssignment(scope, read, readRoot, model, clientCap, cancellationToken)
               || HasClientCapInitializer(scope, read, readRoot, model, httpClient, clientCap, cancellationToken);
    }

    private static bool HasClientCapAssignment(
        SyntaxNode scope,
        InvocationExpressionSyntax read,
        string readRoot,
        SemanticModel model,
        IPropertySymbol clientCap,
        CancellationToken cancellationToken)
    {
        foreach (var assignment in scope.DescendantNodes().OfType<AssignmentExpressionSyntax>())
        {
            if (assignment.IsKind(SyntaxKind.SimpleAssignmentExpression)
                && assignment.Left is MemberAccessExpressionSyntax access
                && SameRoot(access, readRoot)
                && IsResolvedProperty(access, model, clientCap, cancellationToken)
                && Dominates(assignment, read, scope)
                && !IsReassignedBetween(scope, assignment, read, readRoot))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasClientCapInitializer(
        SyntaxNode scope,
        InvocationExpressionSyntax read,
        string readRoot,
        SemanticModel model,
        INamedTypeSymbol httpClient,
        IPropertySymbol clientCap,
        CancellationToken cancellationToken)
    {
        foreach (var declarator in scope.DescendantNodes().OfType<VariableDeclaratorSyntax>())
        {
            if (declarator.Initializer?.Value is BaseObjectCreationExpressionSyntax { Initializer: { } initializer } creation
                && string.Equals(declarator.Identifier.ValueText, readRoot, StringComparison.Ordinal)
                && TypeSymbols.DerivesFrom(model.GetTypeInfo(creation, cancellationToken).Type, httpClient)
                && ContainsClientCapInitializer(initializer, model, clientCap, cancellationToken)
                && Dominates(declarator, read, scope)
                && !IsReassignedBetween(scope, declarator, read, readRoot))
            {
                return true;
            }
        }

        return false;
    }

    private static bool ContainsClientCapInitializer(
        InitializerExpressionSyntax initializer,
        SemanticModel model,
        IPropertySymbol clientCap,
        CancellationToken cancellationToken)
    {
        foreach (var expression in initializer.Expressions)
        {
            if (expression is AssignmentExpressionSyntax assignment
                && assignment.IsKind(SyntaxKind.SimpleAssignmentExpression)
                && IsResolvedProperty(assignment.Left, model, clientCap, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsResolvedProperty(
        ExpressionSyntax expression,
        SemanticModel model,
        IPropertySymbol? expected,
        CancellationToken cancellationToken)
    {
        return expected is not null
               && model.GetSymbolInfo(expression, cancellationToken).Symbol is IPropertySymbol property
               && SymbolEqualityComparer.Default.Equals(property, expected);
    }

    private static IPropertySymbol? GetClientCapProperty(INamedTypeSymbol httpClient)
    {
        return httpClient.GetMembers()
            .OfType<IPropertySymbol>()
            .FirstOrDefault(static property
                => string.Equals(property.Name, ClientCapPropertyName, StringComparison.Ordinal)
                   && property.Parameters.Length is 0);
    }

    /// <summary>
    ///     True when a bound precedes the read and dominates it. A bound is resolved by symbol.
    ///     A bound in another method or in another type cannot be proven to apply to this read,
    ///     so the rule accepts only a bound in the read's own scope.
    /// </summary>
    private static bool HasSizeBound(
        InvocationExpressionSyntax read,
        SemanticModel model,
        INamedTypeSymbol httpContent,
        IPropertySymbol? contentLength,
        INamedTypeSymbol? cancellationTokenType,
        CancellationToken cancellationToken)
    {
        var scope = BlockScope.GetScope(read);
        if (scope is null)
        {
            return false;
        }

        var readRoot = HttpContentChain.ReadReceiver(read.Expression);
        if (readRoot.Length is 0)
        {
            return false;
        }

        var boundVariables = CollectBoundVariables(scope, model, contentLength, readRoot, cancellationToken);
        return HasCappedBufferLoad(scope, read, readRoot, model, httpContent, cancellationTokenType, cancellationToken)
               || HasContentLengthBound(scope, read, readRoot, model, contentLength, boundVariables, cancellationToken);
    }

    /// <summary>
    ///     True when a resolved <c lang="csharp">LoadIntoBufferAsync</c> call on the same content
    ///     chain uses the cap overload with a <c lang="csharp">long</c> argument. The overload may
    ///     also take a <c lang="csharp">CancellationToken</c>, so the token-aware form counts. The
    ///     parameterless overload reads the whole body and does not bound anything.
    /// </summary>
    private static bool HasCappedBufferLoad(
        SyntaxNode scope,
        InvocationExpressionSyntax read,
        string readRoot,
        SemanticModel model,
        INamedTypeSymbol httpContent,
        INamedTypeSymbol? cancellationTokenType,
        CancellationToken cancellationToken)
    {
        foreach (var candidate in scope.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            if (candidate != read
                && SameRoot(candidate.Expression, readRoot)
                && IsCappedBufferLoad(candidate, model, httpContent, cancellationTokenType, cancellationToken)
                && Dominates(candidate, read, scope))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsCappedBufferLoad(
        InvocationExpressionSyntax invocation,
        SemanticModel model,
        INamedTypeSymbol httpContent,
        INamedTypeSymbol? cancellationTokenType,
        CancellationToken cancellationToken)
    {
        return model.GetSymbolInfo(invocation, cancellationToken).Symbol is IMethodSymbol method
               && string.Equals(method.Name, CappedBufferLoadName, StringComparison.Ordinal)
               && TypeSymbols.DerivesFrom(method.ContainingType, httpContent)
               && method.Parameters.Length is >= 1 and <= MaxCapOverloadParameterCount
               && method.Parameters[0].Type.SpecialType is SpecialType.System_Int64
               && (method.Parameters.Length is 1
                   || TypeSymbols.Matches(method.Parameters[1].Type, cancellationTokenType));
    }

    /// <summary>
    ///     True when a <c lang="csharp">ContentLength</c> check on the same content chain bounds
    ///     the read. The read inside the then branch needs a condition that is false when the
    ///     length is null. The read outside it needs a condition that is true when the length is
    ///     null, and a then branch that stops the flow, so a chunked response cannot pass through.
    /// </summary>
    private static bool HasContentLengthBound(
        SyntaxNode scope,
        InvocationExpressionSyntax read,
        string readRoot,
        SemanticModel model,
        IPropertySymbol? contentLength,
        HashSet<ISymbol> boundVariables,
        CancellationToken cancellationToken)
    {
        foreach (var check in scope.DescendantNodes().OfType<IfStatementSyntax>())
        {
            if (InvolvesBound(check.Condition, model, contentLength, boundVariables, readRoot, cancellationToken)
                && IsNullSafeBound(check, read, scope))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     True when a <c lang="csharp">ContentLength</c> check bounds the read. The read inside
    ///     the then branch needs a condition that is false when the length is null. The read
    ///     outside it needs a condition that is true when the length is null, and a then branch
    ///     that stops the flow, so a chunked response cannot pass through.
    /// </summary>
    private static bool IsNullSafeBound(IfStatementSyntax check, InvocationExpressionSyntax read, SyntaxNode scope)
    {
        if (!Dominates(check, read, scope))
        {
            return false;
        }

        var readInThen = check.Statement.Span.Contains(read.Span);
        var holdsWhenNull = TrueWhenNull(check.Condition);

        return readInThen
            ? holdsWhenNull is false
            : holdsWhenNull is true && Terminates(check.Statement);
    }

    /// <summary>
    ///     True when a bound node precedes the read, or encloses it, and no conditional body
    ///     between the bound and the method scope excludes the read. A bound inside a branch the
    ///     read can skip does not bound the read. A lambda or local function boundary between them
    ///     hides when the bound runs, so it rejects too.
    /// </summary>
    private static bool Dominates(SyntaxNode bound, InvocationExpressionSyntax read, SyntaxNode scope)
    {
        if (!bound.Span.Contains(read.Span) && bound.Span.End > read.SpanStart)
        {
            return false;
        }

        for (var node = bound.Parent; node is not null && node != scope; node = node.Parent)
        {
            if (node is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax)
            {
                return false;
            }

            if (node is StatementSyntax statement
                && !statement.Span.Contains(read.Span)
                && IsBranchBody(node))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsBranchBody(SyntaxNode node)
    {
        return node.Parent switch
        {
            IfStatementSyntax ifStatement => ifStatement.Statement == node || ifStatement.Else == node,
            ElseClauseSyntax elseClause => elseClause.Statement == node,
            SwitchSectionSyntax section => section.Statements.Any(statement => ReferenceEquals(statement, node)),
            CatchClauseSyntax catchClause => catchClause.Block == node,
            FinallyClauseSyntax finallyClause => finallyClause.Block == node,
            TryStatementSyntax tryStatement => tryStatement.Block == node,
            _ => IsLoopBody(node)
        };
    }

    private static bool IsLoopBody(SyntaxNode node)
    {
        return node.Parent switch
        {
            ForStatementSyntax forStatement => forStatement.Statement == node,
            CommonForEachStatementSyntax forEachStatement => forEachStatement.Statement == node,
            WhileStatementSyntax whileStatement => whileStatement.Statement == node,
            DoStatementSyntax doStatement => doStatement.Statement == node,
            _ => false
        };
    }

    /// <summary>
    ///     True when every path through the node exits. A conditional return inside the node
    ///     leaves another path open, so it does not terminate the branch.
    /// </summary>
    private static bool Terminates(SyntaxNode node)
    {
        return node switch
        {
            BlockSyntax block => block.Statements.Any(Terminates),
            ThrowStatementSyntax or ReturnStatementSyntax or BreakStatementSyntax
                or ContinueStatementSyntax => true,
            IfStatementSyntax { Else: { } elseClause } ifStatement =>
                Terminates(ifStatement.Statement) && Terminates(elseClause.Statement),
            _ => false
        };
    }

    /// <summary>
    ///     True when the condition involves a resolved <c lang="csharp">ContentLength</c> property
    ///     on the same content chain as the read, or a local that a <c lang="csharp">ContentLength</c>
    ///     expression initialized.
    /// </summary>
    private static bool InvolvesBound(
        ExpressionSyntax condition,
        SemanticModel model,
        IPropertySymbol? contentLength,
        HashSet<ISymbol> boundVariables,
        string readRoot,
        CancellationToken cancellationToken)
    {
        foreach (var node in condition.DescendantNodesAndSelf())
        {
            if (node is MemberAccessExpressionSyntax access
                && SameRoot(access, readRoot)
                && IsResolvedProperty(access, model, contentLength, cancellationToken))
            {
                return true;
            }

            if (node is IdentifierNameSyntax identifier
                && model.GetSymbolInfo(identifier, cancellationToken).Symbol is ILocalSymbol local
                && boundVariables.Contains(local))
            {
                return true;
            }
        }

        return false;
    }

    private static HashSet<ISymbol> CollectBoundVariables(
        SyntaxNode scope,
        SemanticModel model,
        IPropertySymbol? contentLength,
        string readRoot,
        CancellationToken cancellationToken)
    {
        var boundVariables = new HashSet<ISymbol>(SymbolEqualityComparer.Default);

        foreach (var declarator in scope.DescendantNodes().OfType<VariableDeclaratorSyntax>())
        {
            var local = BoundLocal(declarator, model, contentLength, readRoot, cancellationToken);
            if (local is not null)
            {
                boundVariables.Add(local);
            }
        }

        return boundVariables;
    }

    private static ILocalSymbol? BoundLocal(
        VariableDeclaratorSyntax declarator,
        SemanticModel model,
        IPropertySymbol? contentLength,
        string readRoot,
        CancellationToken cancellationToken)
    {
        if (StripParentheses(declarator.Initializer?.Value) is not MemberAccessExpressionSyntax access
            || !SameRoot(access, readRoot)
            || !IsResolvedProperty(access, model, contentLength, cancellationToken)
            || model.GetDeclaredSymbol(declarator, cancellationToken) is not ILocalSymbol local)
        {
            return null;
        }

        return local;
    }

    private static IPropertySymbol? GetContentLengthProperty(INamedTypeSymbol? httpContentHeaders)
    {
        return httpContentHeaders?.GetMembers()
            .OfType<IPropertySymbol>()
            .FirstOrDefault(static property
                => string.Equals(property.Name, ContentLengthName, StringComparison.Ordinal)
                   && property.Parameters.Length is 0);
    }

    /// <summary>
    ///     Three-valued evaluation of a condition when the nullable length operand is null. Null
    ///     means the outcome depends on another operand. A lifted comparison is false when null,
    ///     so a plain greater-than guard does not hold and cannot bound the read.
    /// </summary>
    private static bool? TrueWhenNull(ExpressionSyntax expression)
    {
        if (expression.IsKind(SyntaxKind.ParenthesizedExpression))
        {
            return TrueWhenNull(((ParenthesizedExpressionSyntax)expression).Expression);
        }

        if (expression.IsKind(SyntaxKind.LogicalNotExpression))
        {
            return Not(TrueWhenNull(((PrefixUnaryExpressionSyntax)expression).Operand));
        }

        if (expression.IsKind(SyntaxKind.LogicalAndExpression))
        {
            var andExpression = (BinaryExpressionSyntax)expression;
            return And(TrueWhenNull(andExpression.Left), TrueWhenNull(andExpression.Right));
        }

        if (expression.IsKind(SyntaxKind.LogicalOrExpression))
        {
            var orExpression = (BinaryExpressionSyntax)expression;
            return Or(TrueWhenNull(orExpression.Left), TrueWhenNull(orExpression.Right));
        }

        if (expression.IsKind(SyntaxKind.IsPatternExpression))
        {
            return PatternHoldsWhenNull(((IsPatternExpressionSyntax)expression).Pattern);
        }

        return ComparisonHoldsWhenNull(expression);
    }

    private static bool? ComparisonHoldsWhenNull(ExpressionSyntax expression)
    {
        if (expression.IsKind(SyntaxKind.EqualsExpression))
        {
            return ComparesNull((BinaryExpressionSyntax)expression);
        }

        if (expression.IsKind(SyntaxKind.NotEqualsExpression))
        {
            return Not(ComparesNull((BinaryExpressionSyntax)expression));
        }

        if (expression.Kind()
            is SyntaxKind.GreaterThanExpression
            or SyntaxKind.GreaterThanOrEqualExpression
            or SyntaxKind.LessThanExpression
            or SyntaxKind.LessThanOrEqualExpression)
        {
            return false;
        }

        return null;
    }

    private static bool ComparesNull(BinaryExpressionSyntax comparison)
    {
        return comparison.Left.IsKind(SyntaxKind.NullLiteralExpression)
               || comparison.Right.IsKind(SyntaxKind.NullLiteralExpression);
    }

    private static bool? PatternHoldsWhenNull(PatternSyntax pattern)
    {
        if (pattern is RelationalPatternSyntax)
        {
            return false;
        }

        if (pattern is ConstantPatternSyntax { Expression: { } constantExpression })
        {
            return constantExpression.IsKind(SyntaxKind.NullLiteralExpression);
        }

        if (pattern is UnaryPatternSyntax negated)
        {
            return Not(PatternHoldsWhenNull(negated.Pattern));
        }

        if (pattern is ParenthesizedPatternSyntax parenthesized)
        {
            return PatternHoldsWhenNull(parenthesized.Pattern);
        }

        return BinaryPatternHoldsWhenNull(pattern);
    }

    private static bool? BinaryPatternHoldsWhenNull(PatternSyntax pattern)
    {
        if (pattern is not BinaryPatternSyntax binary)
        {
            return null;
        }

        return binary.IsKind(SyntaxKind.OrPattern)
            ? Or(PatternHoldsWhenNull(binary.Left), PatternHoldsWhenNull(binary.Right))
            : And(PatternHoldsWhenNull(binary.Left), PatternHoldsWhenNull(binary.Right));
    }

    private static bool? And(bool? left, bool? right)
    {
        return left is false || right is false
            ? false
            : left is true && right is true
                ? true
                : null;
    }

    private static bool? Or(bool? left, bool? right)
    {
        return left is true || right is true
            ? true
            : left is false && right is false
                ? false
                : null;
    }

    private static bool? Not(bool? value)
    {
        return value switch
        {
            true => false,
            false => true,
            _ => null
        };
    }

    /// <summary>
    ///     True when the expression sits on the read receiver chain, so a bound and a read are tied
    ///     to the same instance. The chain is the member path that
    ///     <see cref="HttpContentChain.MemberPath" /> returns, which keeps a leading
    ///     <c lang="csharp">this</c>, so a bound on one field does not match a read on another field.
    /// </summary>
    private static bool SameRoot(ExpressionSyntax expression, string readRoot)
    {
        var path = HttpContentChain.MemberPath(expression);
        return string.Equals(path, readRoot, StringComparison.Ordinal)
               || (readRoot.Length > 0 && path.StartsWith(readRoot + ".", StringComparison.Ordinal));
    }

    private static bool IsReassignedBetween(
        SyntaxNode scope,
        SyntaxNode bound,
        InvocationExpressionSyntax read,
        string readRoot)
    {
        foreach (var assignment in scope.DescendantNodes().OfType<AssignmentExpressionSyntax>())
        {
            if (assignment.SpanStart > bound.Span.End
                && assignment.Span.End < read.SpanStart
                && assignment.IsKind(SyntaxKind.SimpleAssignmentExpression)
                && string.Equals(HttpContentChain.MemberPath(assignment.Left), readRoot, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static ExpressionSyntax? StripParentheses(ExpressionSyntax? expression)
    {
        return expression is null ? null : ExpressionUnwrapper.Parentheses(expression);
    }
}
