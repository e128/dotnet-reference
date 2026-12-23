using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Performance;

/// <summary>
///     Code fix for E128190: turns a reported synchronous <c lang="csharp">FileStream</c>
///     creation into an asynchronous one. A constant <c lang="csharp">false</c> useAsync
///     literal flips to <c lang="csharp">true</c>, a <c lang="csharp">FileOptions</c> argument
///     gains the Asynchronous bit, and an omitted switch argument is appended. The fix
///     registers only when a caller awaits asynchronous I/O on the receiving local.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(FileStreamUseAsyncCodeFixProvider))]
[Shared]
public sealed class FileStreamUseAsyncCodeFixProvider : E128CodeFixProviderBase
{
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [FileStreamWithoutUseAsyncAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        if (root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true)
                is not BaseObjectCreationExpressionSyntax creation)
        {
            return;
        }

        var rootAndModel = await FixSyntax.GetRootAndSemanticModelAsync(context.Document, context.CancellationToken).ConfigureAwait(false);
        if (rootAndModel is null)
        {
            return;
        }

        var semanticModel = rootAndModel.Value.SemanticModel;
        var cancellationToken = context.CancellationToken;

        if (LocalTargets.FromCreation(creation, semanticModel, cancellationToken) is not { } local
            || semanticModel.GetSymbolInfo(creation, cancellationToken).Symbol is not IMethodSymbol constructor
            || !FileStreamWithoutUseAsyncAnalyzer.HasAwaitedConsumption(creation, local, semanticModel, cancellationToken))
        {
            return;
        }

        var newCreation = TryBuildRewrite(creation, constructor, semanticModel);
        if (newCreation is null)
        {
            return;
        }

        var newRoot = root.ReplaceNode(creation, newCreation);
        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Enable asynchronous I/O",
            nameof(FileStreamUseAsyncCodeFixProvider),
            _ => Task.FromResult(context.Document.WithSyntaxRoot(newRoot)));
    }

    private static BaseObjectCreationExpressionSyntax? TryBuildRewrite(
        BaseObjectCreationExpressionSyntax creation,
        IMethodSymbol constructor,
        SemanticModel semanticModel)
    {
        var useAsyncArgument = FindArgument(creation, constructor, "useAsync");
        if (FindParameter(constructor, "useAsync") is not null)
        {
            if (useAsyncArgument is null)
            {
                return AppendNamedTrue(creation, "useAsync");
            }

            if (ExpressionUnwrapper.Parentheses(useAsyncArgument.Expression) is LiteralExpressionSyntax literal
                && literal.IsKind(SyntaxKind.FalseLiteralExpression))
            {
                var replacement = SyntaxFactory
                    .LiteralExpression(SyntaxKind.TrueLiteralExpression, SyntaxFactory.Token(SyntaxKind.TrueKeyword))
                    .WithTriviaFrom(useAsyncArgument.Expression);
                var useAsyncList = creation.ArgumentList;
                if (useAsyncList is null)
                {
                    return creation;
                }

                return creation.WithArgumentList(
                    useAsyncList.ReplaceNode(useAsyncArgument.Expression, replacement));
            }

            return null;
        }

        if (FindParameter(constructor, "options") is not { } optionsParameter)
        {
            return null;
        }

        var optionsArgument = FindArgument(creation, constructor, "options");
        if (optionsArgument is null)
        {
            return AppendNamedAsynchronous(creation, optionsParameter, semanticModel);
        }

        if (BuildAsynchronousUnion(optionsArgument.Expression, optionsParameter, semanticModel)
            is not { } union)
        {
            return null;
        }

        var argumentList = creation.ArgumentList;
        if (argumentList is null)
        {
            return creation;
        }

        return creation.WithArgumentList(
            argumentList.ReplaceNode(
                optionsArgument.Expression,
                union));
    }

    private static ExpressionSyntax? BuildAsynchronousUnion(
        ExpressionSyntax expression,
        IParameterSymbol optionsParameter,
        SemanticModel semanticModel)
    {
        if (optionsParameter.Type is not INamedTypeSymbol optionsType)
        {
            return null;
        }

        var typeName = SyntaxFactory.ParseTypeName(
            optionsType.ToMinimalDisplayString(semanticModel, expression.SpanStart));
        var asynchronous = SyntaxFactory.ParseExpression(
            typeName.ToFullString() + ".Asynchronous");
        var operand = expression.WithoutTrivia();
        if (NeedsParentheses(operand))
        {
            operand = SyntaxFactory.ParenthesizedExpression(operand);
        }

        var text = operand.ToFullString() + " | " + asynchronous.ToFullString();
        return SyntaxFactory.ParseExpression(text).WithTriviaFrom(expression);
    }

    /// <summary>
    ///     Precedence contract: true when the expression binds looser than the <c lang="csharp">|</c>
    ///     operator and needs parentheses as its left operand. This differs from
    ///     <see cref="FixSyntax.ParenthesizeIfNeeded" />, which is a primary-expression whitelist for a receiver.
    /// </summary>
    internal static bool NeedsParentheses(ExpressionSyntax expression)
    {
        return expression switch
        {
            BinaryExpressionSyntax binary => IsLowPrecedenceBinary(binary.Kind()),
            ConditionalExpressionSyntax or AssignmentExpressionSyntax => true,
            AnonymousFunctionExpressionSyntax
                or SwitchExpressionSyntax
                or WithExpressionSyntax
                or QueryExpressionSyntax
                or ThrowExpressionSyntax => true,
            _ => false
        };
    }

    private static bool IsLowPrecedenceBinary(SyntaxKind kind)
    {
        return kind is SyntaxKind.LogicalAndExpression
            or SyntaxKind.LogicalOrExpression
            or SyntaxKind.CoalesceExpression;
    }

    private static BaseObjectCreationExpressionSyntax AppendNamedTrue(
        BaseObjectCreationExpressionSyntax creation,
        string parameterName)
    {
        var argument = SyntaxFactory
            .Argument(SyntaxFactory.LiteralExpression(SyntaxKind.TrueLiteralExpression, SyntaxFactory.Token(SyntaxKind.TrueKeyword)))
            .WithNameColon(
                SyntaxFactory.NameColon(
                    SyntaxFactory.IdentifierName(parameterName),
                    SyntaxFactory.Token(SyntaxKind.ColonToken).WithTrailingTrivia(SyntaxFactory.Space)));

        var argumentList = creation.ArgumentList;
        if (argumentList is null)
        {
            return creation;
        }

        return creation.WithArgumentList(
            argumentList.WithArguments(WithAppendedArgument(argumentList.Arguments, argument)));
    }

    private static BaseObjectCreationExpressionSyntax AppendNamedAsynchronous(
        BaseObjectCreationExpressionSyntax creation,
        IParameterSymbol optionsParameter,
        SemanticModel semanticModel)
    {
        var typeName = SyntaxFactory.ParseTypeName(
            optionsParameter.Type.ToMinimalDisplayString(semanticModel, creation.SpanStart));
        var value = SyntaxFactory.ParseExpression(typeName.ToFullString() + ".Asynchronous");

        var argument = SyntaxFactory
            .Argument(value)
            .WithNameColon(
                SyntaxFactory.NameColon(
                    SyntaxFactory.IdentifierName("options"),
                    SyntaxFactory.Token(SyntaxKind.ColonToken).WithTrailingTrivia(SyntaxFactory.Space)));

        var argumentList = creation.ArgumentList;
        if (argumentList is null)
        {
            return creation;
        }

        return creation.WithArgumentList(
            argumentList.WithArguments(WithAppendedArgument(argumentList.Arguments, argument)));
    }

    /// <summary>
    ///     Appends one argument and writes the separating comma itself. A plain list append
    ///     leaves the comma without trivia, so the new argument would join the last one.
    /// </summary>
    private static SeparatedSyntaxList<ArgumentSyntax> WithAppendedArgument(
        SeparatedSyntaxList<ArgumentSyntax> arguments,
        ArgumentSyntax newArgument)
    {
        var nodes = new List<ArgumentSyntax>();
        var separators = new List<SyntaxToken>();

        foreach (var argument in arguments)
        {
            if (nodes.Count is not 0)
            {
                separators.Add(SyntaxFactory.Token(SyntaxKind.CommaToken).WithTrailingTrivia(SyntaxFactory.Space));
            }

            nodes.Add(argument);
        }

        if (nodes.Count is not 0)
        {
            separators.Add(SyntaxFactory.Token(SyntaxKind.CommaToken).WithTrailingTrivia(SyntaxFactory.Space));
        }

        nodes.Add(newArgument);
        return SyntaxFactory.SeparatedList(nodes, separators);
    }

    private static ArgumentSyntax? FindArgument(
        BaseObjectCreationExpressionSyntax creation,
        IMethodSymbol constructor,
        string parameterName)
    {
        if (creation.ArgumentList is null)
        {
            return null;
        }

        var nextPositional = 0;
        foreach (var argument in creation.ArgumentList.Arguments)
        {
            if (argument.NameColon is null)
            {
                var positional = nextPositional < constructor.Parameters.Length
                    ? constructor.Parameters[nextPositional]
                    : null;
                nextPositional++;

                if (MatchesParameter(positional, parameterName))
                {
                    return argument;
                }

                continue;
            }

            var named = FindParameter(constructor, argument.NameColon.Name.Identifier.ValueText);
            if (named is not null)
            {
                nextPositional = Math.Max(nextPositional, named.Ordinal + 1);
            }

            if (MatchesParameter(named, parameterName))
            {
                return argument;
            }
        }

        return null;
    }

    private static bool MatchesParameter(IParameterSymbol? parameter, string parameterName)
    {
        return parameter is not null
               && string.Equals(parameter.Name, parameterName, StringComparison.Ordinal);
    }

    private static IParameterSymbol? FindParameter(IMethodSymbol constructor, string name)
    {
        return constructor.Parameters.FirstOrDefault(
            parameter => string.Equals(parameter.Name, name, StringComparison.Ordinal));
    }
}
