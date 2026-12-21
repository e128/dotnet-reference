using System;
using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Formatting;

namespace E128.Analyzers.Reliability;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(FindNodeTieBreakCodeFixProvider))]
[Shared]
public sealed class FindNodeTieBreakCodeFixProvider : E128CodeFixProviderBase
{
    private const string TieBreakParameterName = "getInnermostNodeForTie";

    private const string FindNodeName = "FindNode";

    private const string RegisterNodeFixName = "RegisterNodeFix";

    public override ImmutableArray<string> FixableDiagnosticIds =>
        [FindNodeTieBreakAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        if (root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true) is not InvocationExpressionSyntax invocation
            || InvocationNames.GetName(invocation) is not { } name
            || !(string.Equals(name, FindNodeName, StringComparison.Ordinal)
                 || string.Equals(name, RegisterNodeFixName, StringComparison.Ordinal)))
        {
            return;
        }

        var rootAndModel = await FixSyntax.GetRootAndSemanticModelAsync(context.Document, context.CancellationToken).ConfigureAwait(false);
        if (rootAndModel is null
            || rootAndModel.Value.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol method)
        {
            return;
        }

        if (TryWithTieBreak(invocation, method, rootAndModel.Value.SemanticModel, context.CancellationToken) is not { } updated)
        {
            return;
        }

        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Pass getInnermostNodeForTie: true",
            nameof(FindNodeTieBreakCodeFixProvider),
            cancellationToken => ReplaceAsync(context.Document, root, invocation, updated, cancellationToken));
    }

    private static InvocationExpressionSyntax? TryWithTieBreak(
        InvocationExpressionSyntax invocation,
        IMethodSymbol method,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        var arguments = invocation.ArgumentList.Arguments;
        for (var index = 0; index < arguments.Count; index++)
        {
            var argument = arguments[index];
            var parameter = ArgumentParameter(argument, index, method);
            if (parameter is null
                || !string.Equals(parameter.Name, TieBreakParameterName, StringComparison.Ordinal))
            {
                continue;
            }

            var constant = semanticModel.GetConstantValue(argument.Expression, cancellationToken);
            if (!constant.HasValue || constant.Value is not bool value || value)
            {
                return null;
            }

            var replacement = argument.WithExpression(
                SyntaxFactory.LiteralExpression(SyntaxKind.TrueLiteralExpression)
                    .WithTriviaFrom(argument.Expression));
            return WithArguments(invocation, arguments.Replace(argument, replacement));
        }

        return WithArguments(invocation, arguments.Add(BuildTieBreakArgument()));
    }

    private static IParameterSymbol? ArgumentParameter(ArgumentSyntax argument, int index, IMethodSymbol method)
    {
        if (argument.NameColon is { } nameColon)
        {
            var name = nameColon.Name.Identifier.ValueText;
            foreach (var parameter in method.Parameters)
            {
                if (string.Equals(parameter.Name, name, StringComparison.Ordinal))
                {
                    return parameter;
                }
            }

            return null;
        }

        return index < method.Parameters.Length ? method.Parameters[index] : null;
    }

    private static ArgumentSyntax BuildTieBreakArgument()
    {
        return SyntaxFactory.Argument(
            SyntaxFactory.NameColon(SyntaxFactory.IdentifierName(TieBreakParameterName)),
            default,
            SyntaxFactory.LiteralExpression(SyntaxKind.TrueLiteralExpression));
    }

    private static InvocationExpressionSyntax WithArguments(
        InvocationExpressionSyntax invocation,
        SeparatedSyntaxList<ArgumentSyntax> arguments)
    {
        return invocation
            .WithArgumentList(invocation.ArgumentList.WithArguments(arguments))
            .WithAdditionalAnnotations(Formatter.Annotation);
    }

    private static Task<Document> ReplaceAsync(
        Document document,
        SyntaxNode root,
        InvocationExpressionSyntax invocation,
        InvocationExpressionSyntax updated,
        CancellationToken cancellationToken)
    {
        _ = cancellationToken;
        return Task.FromResult(document.WithSyntaxRoot(root.ReplaceNode(invocation, updated)));
    }
}
