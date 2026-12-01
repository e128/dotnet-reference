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
///     E128269: Reports a <c lang="csharp">SyntaxReference.GetSyntax</c> call on an element of
///     <c lang="csharp">ISymbol.DeclaringSyntaxReferences</c> when a <c lang="csharp">SemanticModel</c>
///     is in scope and nothing compares the syntax trees. A symbol that is not a local can declare
///     itself in another file. A <c lang="csharp">SemanticModel</c> method throws
///     <c lang="csharp">ArgumentException</c> for a node from another tree, and the throw shows as
///     AD0001 in the consumer build.
/// </summary>
/// <remarks>
///     The rule reads the producing method. It stays silent for a local, parameter, or range
///     variable symbol, for a method that takes no model and never reads the model of a context
///     parameter, and for a type that reads <c lang="csharp">SyntaxTree</c> anywhere, because the guard can sit in a caller.
///     It reports a foreach loop once, at the first call on the loop variable.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CrossTreeSemanticModelAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128269";

    internal const string ModelExpressionKey = "ModelExpression";

    internal const string ReferenceVariableKey = "ReferenceVariable";

    private const string SymbolMetadataName = "Microsoft.CodeAnalysis.ISymbol";

    private const string SyntaxReferenceMetadataName = "Microsoft.CodeAnalysis.SyntaxReference";

    private const string SemanticModelMetadataName = "Microsoft.CodeAnalysis.SemanticModel";

    private const string LocalSymbolMetadataName = "Microsoft.CodeAnalysis.ILocalSymbol";

    private const string ParameterSymbolMetadataName = "Microsoft.CodeAnalysis.IParameterSymbol";

    private const string RangeVariableSymbolMetadataName = "Microsoft.CodeAnalysis.IRangeVariableSymbol";

    private const string GetSyntaxName = "GetSyntax";

    private const string DeclaringReferencesName = "DeclaringSyntaxReferences";

    private const string SyntaxTreeName = "SyntaxTree";

    private const string SemanticModelName = "SemanticModel";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Declaration syntax is read without a syntax tree check",
        "'GetSyntax' on a declaring reference can return a node from another syntax tree: compare 'SyntaxTree' with the semantic model's tree first",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "A symbol that is not a local can declare itself in another file, so an element of " +
        "DeclaringSyntaxReferences can hold a node from a different syntax tree. A SemanticModel method " +
        "throws ArgumentException for a node from another tree, and the analyzer then fails with AD0001. " +
        "Skip the reference when its SyntaxTree differs from the model's SyntaxTree, or resolve a model " +
        "for the other tree.");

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
        var types = RoslynTypes.TryCreate(context.Compilation);
        if (types is null)
        {
            return;
        }

        context.RegisterSyntaxNodeAction(
            nodeContext => AnalyzeInvocation(nodeContext, types),
            SyntaxKind.InvocationExpression);
    }

    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context, RoslynTypes types)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (GetReceiver(invocation) is not { } receiver || !IsGetSyntaxCall(invocation, context, types))
        {
            return;
        }

        var model = context.SemanticModel;
        var token = context.CancellationToken;
        if (FindSource(receiver, invocation, model, types, token) is not { } source
            || IsLocalKind(model.GetTypeInfo(source.SymbolExpression, token).Type, types)
            || source.Loop is { } loop && !IsFirstCallInLoop(loop, invocation)
            || CollectModelExpressions(invocation, model, types, token) is not { Count: > 0 } models
            || ReadsSyntaxTree(invocation))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            invocation.GetLocation(),
            BuildProperties(source, models)));
    }

    private static ImmutableDictionary<string, string?> BuildProperties(
        DeclarationSource source,
        List<string> models)
    {
        if (source.Loop is not { } loop || models.Count is not 1)
        {
            return [];
        }

        return ImmutableDictionary<string, string?>.Empty
            .Add(ModelExpressionKey, models[0])
            .Add(ReferenceVariableKey, loop.Identifier.ValueText);
    }

    private static ExpressionSyntax? GetReceiver(InvocationExpressionSyntax invocation)
    {
        return invocation.Expression switch
        {
            MemberAccessExpressionSyntax access
                when string.Equals(access.Name.Identifier.ValueText, GetSyntaxName, StringComparison.Ordinal)
                => ExpressionUnwrapper.Parentheses(access.Expression),
            MemberBindingExpressionSyntax binding
                when string.Equals(binding.Name.Identifier.ValueText, GetSyntaxName, StringComparison.Ordinal)
                    && invocation.Parent is ConditionalAccessExpressionSyntax conditional
                => ExpressionUnwrapper.Parentheses(conditional.Expression),
            _ => null,
        };
    }

    private static bool IsGetSyntaxCall(
        InvocationExpressionSyntax invocation,
        SyntaxNodeAnalysisContext context,
        RoslynTypes types)
    {
        return context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is IMethodSymbol method
               && TypeSymbols.Matches(method.ContainingType, types.SyntaxReference);
    }

    private static DeclarationSource? FindSource(
        ExpressionSyntax receiver,
        InvocationExpressionSyntax invocation,
        SemanticModel model,
        RoslynTypes types,
        CancellationToken token)
    {
        switch (receiver)
        {
            case ElementAccessExpressionSyntax element:
                return AsSource(element.Expression, null, model, types, token);
            case InvocationExpressionSyntax
            {
                Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "First" or "FirstOrDefault" } call
            }:
                return AsSource(call.Expression, null, model, types, token);
            case IdentifierNameSyntax name:
                return FindLoop(name, invocation) is { } loop
                    ? AsSource(loop.Expression, loop, model, types, token)
                    : null;
            default:
                return null;
        }
    }

    private static ForEachStatementSyntax? FindLoop(IdentifierNameSyntax name, SyntaxNode invocation)
    {
        return invocation.Ancestors()
            .OfType<ForEachStatementSyntax>()
            .FirstOrDefault(loop =>
                string.Equals(loop.Identifier.ValueText, name.Identifier.ValueText, StringComparison.Ordinal)
                && loop.Statement.Span.Contains(invocation.Span));
    }

    private static DeclarationSource? AsSource(
        ExpressionSyntax collection,
        ForEachStatementSyntax? loop,
        SemanticModel model,
        RoslynTypes types,
        CancellationToken token)
    {
        if (ExpressionUnwrapper.Parentheses(collection) is not MemberAccessExpressionSyntax access
            || !string.Equals(access.Name.Identifier.ValueText, DeclaringReferencesName, StringComparison.Ordinal)
            || model.GetSymbolInfo(access, token).Symbol is not IPropertySymbol property
            || !TypeSymbols.Matches(property.ContainingType, types.Symbol))
        {
            return null;
        }

        return new DeclarationSource(access.Expression, loop);
    }

    private static bool IsLocalKind(ITypeSymbol? type, RoslynTypes types)
    {
        return TypeSymbols.Matches(type, types.LocalSymbol)
               || TypeSymbols.Matches(type, types.ParameterSymbol)
               || TypeSymbols.Matches(type, types.RangeVariableSymbol);
    }

    private static bool IsFirstCallInLoop(ForEachStatementSyntax loop, InvocationExpressionSyntax invocation)
    {
        var first = loop.Statement.DescendantNodes()
            .OfType<InvocationExpressionSyntax>()
            .FirstOrDefault(call =>
                GetReceiver(call) is IdentifierNameSyntax receiver
                && string.Equals(receiver.Identifier.ValueText, loop.Identifier.ValueText, StringComparison.Ordinal));

        return first is not null && first.Span == invocation.Span;
    }

    private static List<string> CollectModelExpressions(
        SyntaxNode node,
        SemanticModel model,
        RoslynTypes types,
        CancellationToken token)
    {
        var expressions = new List<string>();
        foreach (var ancestor in node.Ancestors())
        {
            foreach (var parameter in GetParameters(ancestor))
            {
                var expression = model.GetDeclaredSymbol(parameter, token) is { } symbol
                    ? UsedModelExpression(ancestor, symbol, types)
                    : null;

                if (expression is not null && !expressions.Contains(expression))
                {
                    expressions.Add(expression);
                }
            }
        }

        return expressions;
    }

    private static SeparatedSyntaxList<ParameterSyntax> GetParameters(SyntaxNode ancestor)
    {
        return ancestor switch
        {
            BaseMethodDeclarationSyntax method => method.ParameterList.Parameters,
            LocalFunctionStatementSyntax local => local.ParameterList.Parameters,
            ParenthesizedLambdaExpressionSyntax lambda => lambda.ParameterList.Parameters,
            SimpleLambdaExpressionSyntax simple => SyntaxFactory.SingletonSeparatedList(simple.Parameter),
            AnonymousMethodExpressionSyntax { ParameterList: { } list } => list.Parameters,
            _ => [],
        };
    }

    private static string? UsedModelExpression(SyntaxNode scope, IParameterSymbol parameter, RoslynTypes types)
    {
        var uses = scope.DescendantNodes()
            .OfType<IdentifierNameSyntax>()
            .Where(name => string.Equals(name.Identifier.ValueText, parameter.Name, StringComparison.Ordinal));

        if (TypeSymbols.DerivesFrom(parameter.Type, types.SemanticModel))
        {
            return uses.Any() ? parameter.Name : null;
        }

        var exposesModel = parameter.Type.GetMembers(SemanticModelName)
            .OfType<IPropertySymbol>()
            .Any(property => !property.IsStatic
                             && property.DeclaredAccessibility is Accessibility.Public
                             && TypeSymbols.DerivesFrom(property.Type, types.SemanticModel));

        return exposesModel && uses.Any(IsContextModelUse)
            ? parameter.Name + "." + SemanticModelName
            : null;
    }

    private static bool IsContextModelUse(IdentifierNameSyntax name)
    {
        return name.Parent switch
        {
            ArgumentSyntax => true,
            MemberAccessExpressionSyntax access =>
                access.Expression == name
                && string.Equals(access.Name.Identifier.ValueText, SemanticModelName, StringComparison.Ordinal),
            _ => false,
        };
    }

    private static bool ReadsSyntaxTree(SyntaxNode node)
    {
        var type = node.Ancestors().OfType<TypeDeclarationSyntax>().FirstOrDefault();
        return type is not null
               && type.DescendantNodes().Any(IsSyntaxTreeAccess);
    }

    private static bool IsSyntaxTreeAccess(SyntaxNode node)
    {
        return node switch
        {
            MemberAccessExpressionSyntax access =>
                string.Equals(access.Name.Identifier.ValueText, SyntaxTreeName, StringComparison.Ordinal),
            MemberBindingExpressionSyntax binding =>
                string.Equals(binding.Name.Identifier.ValueText, SyntaxTreeName, StringComparison.Ordinal),
            _ => false,
        };
    }

    private sealed class DeclarationSource
    {
        internal DeclarationSource(ExpressionSyntax symbolExpression, ForEachStatementSyntax? loop)
        {
            SymbolExpression = symbolExpression;
            Loop = loop;
        }

        internal ExpressionSyntax SymbolExpression { get; }

        internal ForEachStatementSyntax? Loop { get; }
    }

    private sealed class RoslynTypes
    {
        private RoslynTypes(
            INamedTypeSymbol symbol,
            INamedTypeSymbol syntaxReference,
            INamedTypeSymbol semanticModel,
            INamedTypeSymbol? localSymbol,
            INamedTypeSymbol? parameterSymbol,
            INamedTypeSymbol? rangeVariableSymbol)
        {
            Symbol = symbol;
            SyntaxReference = syntaxReference;
            SemanticModel = semanticModel;
            LocalSymbol = localSymbol;
            ParameterSymbol = parameterSymbol;
            RangeVariableSymbol = rangeVariableSymbol;
        }

        internal INamedTypeSymbol Symbol { get; }

        internal INamedTypeSymbol SyntaxReference { get; }

        internal INamedTypeSymbol SemanticModel { get; }

        internal INamedTypeSymbol? LocalSymbol { get; }

        internal INamedTypeSymbol? ParameterSymbol { get; }

        internal INamedTypeSymbol? RangeVariableSymbol { get; }

        internal static RoslynTypes? TryCreate(Compilation compilation)
        {
            var symbol = compilation.GetTypeByMetadataName(SymbolMetadataName);
            var syntaxReference = compilation.GetTypeByMetadataName(SyntaxReferenceMetadataName);
            var semanticModel = compilation.GetTypeByMetadataName(SemanticModelMetadataName);

            return symbol is null || syntaxReference is null || semanticModel is null
                ? null
                : new RoslynTypes(
                    symbol,
                    syntaxReference,
                    semanticModel,
                    compilation.GetTypeByMetadataName(LocalSymbolMetadataName),
                    compilation.GetTypeByMetadataName(ParameterSymbolMetadataName),
                    compilation.GetTypeByMetadataName(RangeVariableSymbolMetadataName));
        }
    }
}
