using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128465: Reports a <c lang="csharp">ChannelWriter&lt;T&gt;.TryWrite</c> call used as a statement on a
///     channel that the same type or method creates with <c lang="csharp">Channel.CreateBounded</c> in the
///     default wait mode. A full bounded channel returns false, and the statement drops the item.
/// </summary>
/// <remarks>
///     The rule reports only when every creation of the channel is provably bounded in wait mode. It
///     follows a local, a private field, a private property, and a copied <c lang="csharp">Writer</c>
///     within one syntax tree. It stays silent on an unbounded channel, a drop mode, an options value
///     it cannot read, an item-dropped callback, a parameter, and an explicit discard such as
///     <c lang="csharp">_ = writer.TryWrite(x)</c>. No code fix: the caller chooses between a
///     rejection, <c lang="csharp">WriteAsync</c>, and a retry.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ChannelTryWriteDiscardedAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128465";

    private const string WriterMetadataName = "System.Threading.Channels.ChannelWriter`1";
    private const string ChannelMetadataName = "System.Threading.Channels.Channel";
    private const int MaxDepth = 4;

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Bounded channel TryWrite result is discarded",
        "'TryWrite' returns false when this bounded channel is full, and the statement discards the result, so the item is lost without a signal: test the result or await 'WriteAsync'",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "A bounded channel in wait mode rejects a TryWrite when it is full. A statement that ignores the " +
        "bool result drops the item with no branch and no signal. Reject the work, await WriteAsync, or " +
        "retry with a timeout.");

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
            var writerTypes = MetadataTypes.Find(start.Compilation, WriterMetadataName);
            var channelTypes = MetadataTypes.Find(start.Compilation, ChannelMetadataName);
            if (writerTypes.IsEmpty || channelTypes.IsEmpty)
            {
                return;
            }

            start.RegisterSyntaxNodeAction(
                nodeContext => Analyze(nodeContext, writerTypes, channelTypes),
                SyntaxKind.ExpressionStatement);
        });
    }

    private static void Analyze(
        SyntaxNodeAnalysisContext context,
        ImmutableArray<INamedTypeSymbol> writerTypes,
        ImmutableArray<INamedTypeSymbol> channelTypes)
    {
        var statement = (ExpressionStatementSyntax)context.Node;
        if (statement.Expression is not InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax access } call
            || !string.Equals(access.Name.Identifier.ValueText, "TryWrite", StringComparison.Ordinal)
            || context.SemanticModel.GetSymbolInfo(call, context.CancellationToken).Symbol is not IMethodSymbol method
            || !MetadataTypes.ContainsOriginalDefinition(writerTypes, method.ContainingType))
        {
            return;
        }

        var creations = new List<ExpressionSyntax>();
        if (!CollectCreations(context.SemanticModel, access.Expression, 0, creations, context.CancellationToken)
            || creations.Count is 0
            || !creations.TrueForAll(creation =>
                IsBoundedWaitCreation(context.SemanticModel, creation, channelTypes, context.CancellationToken)))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, call.GetLocation()));
    }

    private static bool CollectCreations(
        SemanticModel model,
        ExpressionSyntax expression,
        int depth,
        List<ExpressionSyntax> creations,
        CancellationToken cancellationToken)
    {
        var pending = new Stack<(ExpressionSyntax Expression, int Depth)>();
        pending.Push((expression, depth));
        while (pending.Count > 0)
        {
            var (current, currentDepth) = pending.Pop();
            if (currentDepth > MaxDepth)
            {
                return false;
            }

            if (current is MemberAccessExpressionSyntax writerAccess
                && string.Equals(writerAccess.Name.Identifier.ValueText, "Writer", StringComparison.Ordinal))
            {
                pending.Push((writerAccess.Expression, currentDepth + 1));
                continue;
            }

            if (current is InvocationExpressionSyntax)
            {
                creations.Add(current);
                continue;
            }

            var values = new List<ExpressionSyntax>();
            if (model.GetSymbolInfo(current, cancellationToken).Symbol is not { } symbol
                || !TryCollectValues(model, symbol, values, cancellationToken)
                || values.Count is 0)
            {
                return false;
            }

            foreach (var value in values)
            {
                pending.Push((value, currentDepth + 1));
            }
        }

        return true;
    }

    private static bool TryCollectValues(
        SemanticModel model,
        ISymbol symbol,
        List<ExpressionSyntax> values,
        CancellationToken cancellationToken)
    {
        var scopes = new List<SyntaxNode>(1);
        if (symbol is ILocalSymbol)
        {
            var declaration = symbol.DeclaringSyntaxReferences
                .Select(reference => reference.GetSyntax(cancellationToken))
                .FirstOrDefault();
            var member = declaration?.FirstAncestorOrSelf<MemberDeclarationSyntax>();
            var scope = member is GlobalStatementSyntax global ? global.Parent : member;
            if (scope is null)
            {
                return false;
            }

            scopes.Add(scope);
        }
        else if (symbol is IFieldSymbol or IPropertySymbol && symbol.DeclaredAccessibility is Accessibility.Private)
        {
            scopes.AddRange(symbol.ContainingType.DeclaringSyntaxReferences
                .Select(reference => reference.GetSyntax(cancellationToken)));
        }
        else
        {
            return false;
        }

        return CollectDeclaredValues(model, symbol, values, cancellationToken)
               && CollectAssignedValues(model, symbol, scopes, values, cancellationToken);
    }

    private static bool CollectDeclaredValues(
        SemanticModel model,
        ISymbol symbol,
        List<ExpressionSyntax> values,
        CancellationToken cancellationToken)
    {
        foreach (var reference in symbol.DeclaringSyntaxReferences)
        {
            if (!ReferenceEquals(reference.SyntaxTree, model.SyntaxTree))
            {
                return false;
            }

            var declaration = reference.GetSyntax(cancellationToken);
            if (declaration is VariableDeclaratorSyntax { Initializer: { } variableInitializer })
            {
                values.Add(variableInitializer.Value);
            }
            else if (declaration is PropertyDeclarationSyntax property)
            {
                if (property.ExpressionBody is not null || HasAccessorBody(property))
                {
                    return false;
                }

                if (property.Initializer is { } propertyInitializer)
                {
                    values.Add(propertyInitializer.Value);
                }
            }
        }

        return true;
    }

    private static bool CollectAssignedValues(
        SemanticModel model,
        ISymbol symbol,
        List<SyntaxNode> scopes,
        List<ExpressionSyntax> values,
        CancellationToken cancellationToken)
    {
        foreach (var scope in scopes)
        {
            if (!ReferenceEquals(scope.SyntaxTree, model.SyntaxTree))
            {
                return false;
            }

            foreach (var assignment in scope.DescendantNodes().OfType<AssignmentExpressionSyntax>())
            {
                if (assignment.Kind() is not (SyntaxKind.SimpleAssignmentExpression or SyntaxKind.CoalesceAssignmentExpression)
                    || !string.Equals(NameOf(assignment.Left), symbol.Name, StringComparison.Ordinal)
                    || !SymbolEqualityComparer.Default.Equals(
                        model.GetSymbolInfo(assignment.Left, cancellationToken).Symbol,
                        symbol))
                {
                    continue;
                }

                values.Add(assignment.Right);
            }
        }

        return true;
    }

    private static string? NameOf(ExpressionSyntax expression)
    {
        return expression switch
        {
            IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
            MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
            _ => null
        };
    }

    private static bool HasAccessorBody(PropertyDeclarationSyntax property)
    {
        return property.AccessorList is { } list
               && list.Accessors.Any(static accessor => accessor.Body is not null || accessor.ExpressionBody is not null);
    }

    private static bool IsBoundedWaitCreation(
        SemanticModel model,
        ExpressionSyntax creation,
        ImmutableArray<INamedTypeSymbol> channelTypes,
        CancellationToken cancellationToken)
    {
        if (creation is not InvocationExpressionSyntax { ArgumentList.Arguments: { Count: 1 } arguments } call
            || model.GetSymbolInfo(call, cancellationToken).Symbol is not IMethodSymbol method
            || !string.Equals(method.Name, "CreateBounded", StringComparison.Ordinal)
            || !MetadataTypes.Contains(channelTypes, method.ContainingType))
        {
            return false;
        }

        var argument = arguments[0].Expression;
        var argumentType = model.GetTypeInfo(argument, cancellationToken).Type;
        if (argumentType is { SpecialType: SpecialType.System_Int32 })
        {
            return true;
        }

        return argument is BaseObjectCreationExpressionSyntax creationArgument
               && argumentType is not null
               && string.Equals(argumentType.Name, "BoundedChannelOptions", StringComparison.Ordinal)
               && (creationArgument.Initializer is not { } initializer || !SetsFullMode(initializer));
    }

    private static bool SetsFullMode(InitializerExpressionSyntax initializer)
    {
        return initializer.Expressions.OfType<AssignmentExpressionSyntax>().Any(static assignment =>
            string.Equals(NameOf(assignment.Left), "FullMode", StringComparison.Ordinal));
    }
}
