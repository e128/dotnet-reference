using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Performance;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(ConcurrentDictionaryGetOrAddClosureCodeFixProvider))]
[Shared]
public sealed class ConcurrentDictionaryGetOrAddClosureCodeFixProvider : E128CodeFixProviderBase
{
    private const int GetOrAddArgumentCount = 2;

    private const int MaxStateNameSuffix = 100;

    public override ImmutableArray<string> FixableDiagnosticIds =>
        [ConcurrentDictionaryGetOrAddClosureAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        var node = root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true);
        if (node.FirstAncestorOrSelf<InvocationExpressionSyntax>() is not { } invocation)
        {
            return;
        }

        var model = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (model is null
            || !TryBuildPlan(invocation, model, context.CancellationToken, out var plan)
            || plan is null)
        {
            return;
        }

        var resolved = plan;
        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Use the static GetOrAdd overload",
            nameof(ConcurrentDictionaryGetOrAddClosureCodeFixProvider),
            _ => Task.FromResult(context.Document.WithSyntaxRoot(
                root.ReplaceNode(resolved.Invocation, resolved.Replacement))));
    }

    private static bool TryBuildPlan(
        InvocationExpressionSyntax invocation,
        SemanticModel model,
        CancellationToken cancellationToken,
        out Plan? plan)
    {
        plan = null;
        return TryMatchInvocation(invocation, model, cancellationToken, out var keyArgument, out var factory)
               && keyArgument is not null
               && factory is not null
               && TryBuildPlanForMatch(invocation, keyArgument, factory, model, cancellationToken, out plan);
    }

    private static bool TryBuildPlanForMatch(
        InvocationExpressionSyntax invocation,
        ArgumentSyntax keyArgument,
        LambdaExpressionSyntax factory,
        SemanticModel model,
        CancellationToken cancellationToken,
        out Plan? plan)
    {
        plan = null;
        if (factory.ContainsDirectives
            || !TryGetSingleParameter(factory, out var parameter)
            || parameter is null)
        {
            return false;
        }

        var captures = GetOrAddFactoryCapture.GetCapturedReferences(factory, model, cancellationToken);
        if (captures.IsEmpty || !HasSingleCapturedSymbol(captures))
        {
            return false;
        }

        var stateName = FindStateName(factory, invocation, model);
        if (stateName is null)
        {
            return false;
        }

        var rewrittenLambda = RewriteLambda(factory, parameter, captures, stateName);
        if (rewrittenLambda is null)
        {
            return false;
        }

        var replacement = RewriteInvocation(invocation, keyArgument, rewrittenLambda, captures[0].Symbol);
        if (replacement is null)
        {
            return false;
        }

        plan = new Plan(invocation, replacement);
        return true;
    }

    private static bool TryMatchInvocation(
        InvocationExpressionSyntax invocation,
        SemanticModel model,
        CancellationToken cancellationToken,
        out ArgumentSyntax? keyArgument,
        out LambdaExpressionSyntax? factory)
    {
        keyArgument = null;
        factory = null;
        var dictionaryType = model.Compilation.GetTypeByMetadataName(
            GetOrAddFactoryCapture.DictionaryMetadataName);
        var func2Type = model.Compilation.GetTypeByMetadataName(GetOrAddFactoryCapture.Func2MetadataName);
        var func3Type = model.Compilation.GetTypeByMetadataName(GetOrAddFactoryCapture.Func3MetadataName);
        if (dictionaryType is null
            || func2Type is null
            || func3Type is null
            || !GetOrAddFactoryCapture.HasStateOverload(dictionaryType, func3Type))
        {
            return false;
        }

        return GetOrAddFactoryCapture.TryMatch(
            invocation,
            model,
            dictionaryType,
            func2Type,
            cancellationToken,
            out keyArgument,
            out factory);
    }

    private static bool TryGetSingleParameter(LambdaExpressionSyntax factory, out ParameterSyntax? parameter)
    {
        parameter = null;
        var parameters = factory switch
        {
            SimpleLambdaExpressionSyntax simple => SyntaxFactory.SingletonSeparatedList(simple.Parameter),
            ParenthesizedLambdaExpressionSyntax parenthesized => parenthesized.ParameterList.Parameters,
            _ => default
        };

        if (parameters.Count is not 1
            || parameters[0].Default is not null
            || parameters[0].Modifiers.Count is not 0
            || parameters[0].AttributeLists.Count is not 0)
        {
            return false;
        }

        parameter = parameters[0];
        return true;
    }

    private static bool HasSingleCapturedSymbol(ImmutableArray<GetOrAddFactoryCapture.Capture> captures)
    {
        for (var index = 1; index < captures.Length; index++)
        {
            if (!SymbolEqualityComparer.Default.Equals(captures[0].Symbol, captures[index].Symbol))
            {
                return false;
            }
        }

        return true;
    }

    private static string? FindStateName(
        LambdaExpressionSyntax factory,
        InvocationExpressionSyntax invocation,
        SemanticModel model)
    {
        var tokenNames = factory.DescendantTokens()
            .Where(static token => token.IsKind(SyntaxKind.IdentifierToken))
            .Select(static token => token.ValueText);
        var symbolNames = model.LookupSymbols(invocation.SpanStart)
            .Select(static symbol => symbol.Name);
        var usedNames = new HashSet<string>(tokenNames.Concat(symbolNames), StringComparer.Ordinal);

        for (var suffix = 0; suffix < MaxStateNameSuffix; suffix++)
        {
            var candidate = suffix is 0 ? "arg" : "arg" + suffix.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (!usedNames.Contains(candidate) && IsAvailableName(invocation, model, candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    private static bool IsAvailableName(
        InvocationExpressionSyntax invocation,
        SemanticModel model,
        string candidate)
    {
        return model.LookupSymbols(invocation.SpanStart, name: candidate).IsEmpty;
    }

    private static ParenthesizedLambdaExpressionSyntax? RewriteLambda(
        LambdaExpressionSyntax factory,
        ParameterSyntax parameter,
        ImmutableArray<GetOrAddFactoryCapture.Capture> captures,
        string stateName)
    {
        var rewritten = factory.ReplaceNodes(
            captures.Select(static capture => capture.Identifier),
            (original, _) => SyntaxFactory.IdentifierName(stateName).WithTriviaFrom(original));

        var stateParameter = SyntaxFactory.Parameter(SyntaxFactory.Identifier(stateName));
        var result = rewritten switch
        {
            ParenthesizedLambdaExpressionSyntax parenthesized =>
                parenthesized.WithParameterList(AppendParameter(parenthesized.ParameterList, stateParameter)),
            SimpleLambdaExpressionSyntax simple => SyntaxFactory.ParenthesizedLambdaExpression(
                simple.AsyncKeyword,
                SyntaxFactory.ParameterList(AppendSingleParameter(parameter, stateParameter)),
                simple.ArrowToken,
                simple.Body),
            _ => null
        };

        return result is null ? null : AddStaticModifier(result);
    }

    private static ParenthesizedLambdaExpressionSyntax AddStaticModifier(ParenthesizedLambdaExpressionSyntax lambda)
    {
        var staticToken = SyntaxFactory.Token(SyntaxKind.StaticKeyword)
            .WithTrailingTrivia(SyntaxFactory.Space);
        return lambda.WithModifiers(lambda.Modifiers.Insert(0, staticToken));
    }

    private static ParameterListSyntax AppendParameter(
        ParameterListSyntax parameterList,
        ParameterSyntax stateParameter)
    {
        var parameters = parameterList.Parameters;
        var nodes = new List<SyntaxNodeOrToken>((parameters.Count * 2) + 1);
        for (var index = 0; index < parameters.Count; index++)
        {
            var parameter = index == parameters.Count - 1
                ? parameters[index].WithoutTrailingTrivia()
                : parameters[index];
            nodes.Add(parameter);
            if (index < parameters.Count - 1)
            {
                nodes.Add(parameters.GetSeparator(index));
            }
        }

        nodes.Add(SyntaxFactory.Token(SyntaxKind.CommaToken).WithTrailingTrivia(SyntaxFactory.Space));
        nodes.Add(stateParameter);
        return parameterList.WithParameters(SyntaxFactory.SeparatedList<ParameterSyntax>(nodes));
    }

    private static SeparatedSyntaxList<ParameterSyntax> AppendSingleParameter(
        ParameterSyntax originalParameter,
        ParameterSyntax stateParameter)
    {
        return SyntaxFactory.SeparatedList<ParameterSyntax>(
            new SyntaxNodeOrToken[]
            {
                originalParameter.WithoutTrailingTrivia(),
                SyntaxFactory.Token(SyntaxKind.CommaToken).WithTrailingTrivia(SyntaxFactory.Space),
                stateParameter
            });
    }

    private static InvocationExpressionSyntax? RewriteInvocation(
        InvocationExpressionSyntax invocation,
        ArgumentSyntax keyArgument,
        ParenthesizedLambdaExpressionSyntax factory,
        ISymbol captured)
    {
        if (invocation.ArgumentList.Arguments.Count is not GetOrAddArgumentCount)
        {
            return null;
        }

        var arguments = invocation.ArgumentList.Arguments;
        var capturedName = EscapeIdentifier(captured.Name);
        var stateArgument = SyntaxFactory.Argument(SyntaxFactory.IdentifierName(SyntaxFactory.ParseToken(capturedName)));
        var newArguments = SyntaxFactory.SeparatedList<ArgumentSyntax>(
            new SyntaxNodeOrToken[]
            {
                keyArgument,
                arguments.GetSeparator(0),
                arguments[1].WithExpression(factory.WithTriviaFrom(arguments[1].Expression)),
                SyntaxFactory.Token(SyntaxKind.CommaToken).WithTrailingTrivia(SyntaxFactory.Space),
                stateArgument
            });

        return invocation.WithArgumentList(invocation.ArgumentList.WithArguments(newArguments));
    }

    private static string EscapeIdentifier(string name)
    {
        return SyntaxFacts.GetKeywordKind(name) is not SyntaxKind.None
               || SyntaxFacts.GetContextualKeywordKind(name) is not SyntaxKind.None
            ? "@" + name
            : name;
    }

    private sealed class Plan(InvocationExpressionSyntax invocation, InvocationExpressionSyntax replacement)
    {
        internal InvocationExpressionSyntax Invocation { get; } = invocation;

        internal InvocationExpressionSyntax Replacement { get; } = replacement;
    }
}
