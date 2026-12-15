using System;
using System.Collections.Immutable;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128378: Reports a <c lang="csharp">RemoveNode</c> or <c lang="csharp">RemoveNodes</c> call that
///     passes <c lang="csharp">SyntaxRemoveOptions.KeepNoTrivia</c> for a statement or a member
///     declaration. The option drops the <c lang="csharp">#if</c> and <c lang="csharp">#pragma</c> lines
///     that sit in the trivia of the removed node. An <c lang="csharp">#if</c> line that goes while its
///     <c lang="csharp">#endif</c> stays leaves a compiler error.
/// </summary>
/// <remarks>
///     The first node argument must have a static type that derives from
///     <c lang="csharp">StatementSyntax</c> or <c lang="csharp">MemberDeclarationSyntax</c>. For
///     <c lang="csharp">RemoveNodes</c>, the element type of the collection argument decides. The rule
///     reports the option argument. An options value that reaches the call through a variable stays silent.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class KeepNoTriviaStatementAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128378";

    private const string RemoveOptionsMetadataName = "Microsoft.CodeAnalysis.SyntaxRemoveOptions";

    private const string StatementMetadataName = "Microsoft.CodeAnalysis.CSharp.Syntax.StatementSyntax";

    private const string MemberDeclarationMetadataName = "Microsoft.CodeAnalysis.CSharp.Syntax.MemberDeclarationSyntax";

    private const string RemoveNodeName = "RemoveNode";

    private const string RemoveNodesName = "RemoveNodes";

    private const string KeepNoTriviaName = "KeepNoTrivia";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "KeepNoTrivia removal drops directive lines",
        "KeepNoTrivia drops #if and #pragma lines with the removed statement and leaves a compiler error; keep the directives",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "SyntaxRemoveOptions.KeepNoTrivia removes all trivia of the node, including the directive lines " +
        "that sit in it. A removed statement between #if and #endif takes the #if line and leaves an " +
        "unbalanced #endif. Pass SyntaxRemoveOptions.KeepUnbalancedDirectives to keep the directives.");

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
        var options = context.Compilation.GetTypeByMetadataName(RemoveOptionsMetadataName);
        var statement = context.Compilation.GetTypeByMetadataName(StatementMetadataName);
        var member = context.Compilation.GetTypeByMetadataName(MemberDeclarationMetadataName);
        if (options is null || (statement is null && member is null))
        {
            return;
        }

        context.RegisterSyntaxNodeAction(
            nodeContext => AnalyzeInvocation(nodeContext, options, statement, member),
            SyntaxKind.InvocationExpression);
    }

    private static void AnalyzeInvocation(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol options,
        INamedTypeSymbol? statement,
        INamedTypeSymbol? member)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (!IsRemoveCall(invocation))
        {
            return;
        }

        var model = context.SemanticModel;
        var token = context.CancellationToken;
        if (model.GetSymbolInfo(invocation, token).Symbol is not IMethodSymbol method)
        {
            return;
        }

        var many = string.Equals(method.Name, RemoveNodesName, StringComparison.Ordinal);
        var nodeIndex = method.IsStatic ? 1 : 0;
        var arguments = invocation.ArgumentList.Arguments;
        if ((!many && !string.Equals(method.Name, RemoveNodeName, StringComparison.Ordinal))
            || arguments.Count <= nodeIndex
            || FindKeepNoTrivia(arguments, model, options, token) is not { } optionArgument)
        {
            return;
        }

        var nodeType = GetNodeType(model.GetTypeInfo(arguments[nodeIndex].Expression, token).Type, many);
        if (!TypeSymbols.DerivesFrom(nodeType, statement) && !TypeSymbols.DerivesFrom(nodeType, member))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, optionArgument.Expression.GetLocation()));
    }

    private static bool IsRemoveCall(InvocationExpressionSyntax invocation)
    {
        var name = invocation.Expression switch
        {
            MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
            MemberBindingExpressionSyntax binding => binding.Name.Identifier.ValueText,
            IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
            GenericNameSyntax generic => generic.Identifier.ValueText,
            _ => null,
        };

        return string.Equals(name, RemoveNodeName, StringComparison.Ordinal)
               || string.Equals(name, RemoveNodesName, StringComparison.Ordinal);
    }

    private static ArgumentSyntax? FindKeepNoTrivia(
        SeparatedSyntaxList<ArgumentSyntax> arguments,
        SemanticModel model,
        INamedTypeSymbol options,
        CancellationToken token)
    {
        foreach (var argument in arguments)
        {
            if (model.GetSymbolInfo(argument.Expression, token).Symbol is IFieldSymbol field
                && string.Equals(field.Name, KeepNoTriviaName, StringComparison.Ordinal)
                && TypeSymbols.Matches(field.ContainingType, options))
            {
                return argument;
            }
        }

        return null;
    }

    private static ITypeSymbol? GetNodeType(ITypeSymbol? argumentType, bool many)
    {
        if (!many)
        {
            return argumentType;
        }

        return argumentType switch
        {
            IArrayTypeSymbol array => array.ElementType,
            INamedTypeSymbol named when named.TypeArguments.Length is 1 => named.TypeArguments[0],
            _ => null,
        };
    }
}
