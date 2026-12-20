using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Performance;

/// <summary>
///     E128415: Reports a <c lang="csharp">StringBuilder</c> snapshot built with
///     <c lang="csharp">new StringBuilder(source.ToString())</c> followed by <c lang="csharp">source.Clear()</c>.
///     <c lang="csharp">StringBuilder.MoveChunks</c> moves the chunks without the extra string.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class StringBuilderMoveChunksAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128415";

    internal const string StringBuilderMetadataName = "System.Text.StringBuilder";

    internal const string MoveChunksName = "MoveChunks";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Use StringBuilder.MoveChunks instead of ToString snapshot plus Clear",
        "This snapshot copies the source through a string. Use StringBuilder.MoveChunks to move the chunks.",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true,
        "new StringBuilder(source.ToString()) builds a throwaway string and copies every chunk. " +
        "MoveChunks transfers the chunks to the snapshot and clears the source in place.");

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
            var types = MetadataTypes.Find(start.Compilation, StringBuilderMetadataName);
            if (types.IsEmpty)
            {
                return;
            }

            start.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeDeclaration(nodeContext, types),
                SyntaxKind.LocalDeclarationStatement);
        });
    }

    private static void AnalyzeDeclaration(
        SyntaxNodeAnalysisContext context,
        ImmutableArray<INamedTypeSymbol> types)
    {
        var declaration = (LocalDeclarationStatementSyntax)context.Node;
        if (TryMatch(declaration, context.SemanticModel, types, context.CancellationToken) is null)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, declaration.GetLocation()));
    }

    internal static MoveChunksMatch? TryMatch(
        LocalDeclarationStatementSyntax declaration,
        SemanticModel semanticModel,
        ImmutableArray<INamedTypeSymbol> types,
        System.Threading.CancellationToken cancellationToken)
    {
        if (declaration.Declaration.Variables.Count is not 1
            || declaration.Parent is not BlockSyntax block
            || GetSource(declaration.Declaration.Variables[0], semanticModel, types, cancellationToken) is not { } source
            || FindClear(block, declaration, source) is not { } clear)
        {
            return null;
        }

        return new MoveChunksMatch(source, declaration, clear);
    }

    internal static bool HasRemedy(Compilation compilation)
    {
        foreach (var type in MetadataTypes.Find(compilation, StringBuilderMetadataName))
        {
            foreach (var member in type.GetMembers(MoveChunksName))
            {
                if (member is IMethodSymbol)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static ExpressionSyntax? GetSource(
        VariableDeclaratorSyntax declarator,
        SemanticModel semanticModel,
        ImmutableArray<INamedTypeSymbol> types,
        System.Threading.CancellationToken cancellationToken)
    {
        return GetSingleArgument(declarator.Initializer?.Value, semanticModel, types, cancellationToken) is { } argument
               && argument.Expression is InvocationExpressionSyntax invocation
               && GetToStringReceiver(invocation, semanticModel, types, cancellationToken) is { } receiver
            ? receiver
            : null;
    }

    private static ArgumentSyntax? GetSingleArgument(
        ExpressionSyntax? initializer,
        SemanticModel semanticModel,
        ImmutableArray<INamedTypeSymbol> types,
        System.Threading.CancellationToken cancellationToken)
    {
        ExpressionSyntax creation;
        ArgumentListSyntax? argumentList;
        switch (initializer)
        {
            case ObjectCreationExpressionSyntax objectCreation:
                creation = objectCreation;
                argumentList = objectCreation.ArgumentList;
                break;
            case ImplicitObjectCreationExpressionSyntax implicitCreation:
                creation = implicitCreation;
                argumentList = implicitCreation.ArgumentList;
                break;
            default:
                return null;
        }

        return argumentList?.Arguments.Count is 1
               && semanticModel.GetTypeInfo(creation, cancellationToken).Type is INamedTypeSymbol createdType
               && MetadataTypes.Contains(types, createdType)
            ? argumentList.Arguments[0]
            : null;
    }

    private static ExpressionSyntax? GetToStringReceiver(
        InvocationExpressionSyntax invocation,
        SemanticModel semanticModel,
        ImmutableArray<INamedTypeSymbol> types,
        System.Threading.CancellationToken cancellationToken)
    {
        if (invocation.ArgumentList.Arguments.Count is not 0
            || invocation.Expression is not MemberAccessExpressionSyntax memberAccess
            || !string.Equals(memberAccess.Name.Identifier.ValueText, "ToString", StringComparison.Ordinal)
            || semanticModel.GetSymbolInfo(invocation, cancellationToken).Symbol is not IMethodSymbol method
            || !MetadataTypes.Contains(types, method.ContainingType))
        {
            return null;
        }

        return memberAccess.Expression;
    }

    private static ExpressionStatementSyntax? FindClear(
        BlockSyntax block,
        LocalDeclarationStatementSyntax declaration,
        ExpressionSyntax source)
    {
        var at = block.Statements.IndexOf(declaration);
        if (at < 0)
        {
            return null;
        }

        for (var i = at + 1; i < block.Statements.Count; i++)
        {
            var statement = block.Statements[i];
            if (IsClearCall(statement, source))
            {
                return (ExpressionStatementSyntax)statement;
            }

            if (ReferencesSource(statement, source))
            {
                return null;
            }
        }

        return null;
    }

    private static bool IsClearCall(StatementSyntax statement, ExpressionSyntax source)
    {
        return statement is ExpressionStatementSyntax { Expression: InvocationExpressionSyntax invocation }
               && invocation.ArgumentList.Arguments.Count is 0
               && invocation.Expression is MemberAccessExpressionSyntax memberAccess
               && string.Equals(memberAccess.Name.Identifier.ValueText, "Clear", StringComparison.Ordinal)
               && SyntaxFactory.AreEquivalent(memberAccess.Expression, source);
    }

    private static bool ReferencesSource(StatementSyntax statement, ExpressionSyntax source)
    {
        foreach (var node in statement.DescendantNodesAndSelf().OfType<ExpressionSyntax>())
        {
            if (SyntaxFactory.AreEquivalent(node, source))
            {
                return true;
            }
        }

        return false;
    }

    internal sealed class MoveChunksMatch(
        ExpressionSyntax source,
        LocalDeclarationStatementSyntax declaration,
        ExpressionStatementSyntax clearStatement)
    {
        public ExpressionSyntax Source { get; } = source;

        public LocalDeclarationStatementSyntax Declaration { get; } = declaration;

        public ExpressionStatementSyntax ClearStatement { get; } = clearStatement;
    }
}
