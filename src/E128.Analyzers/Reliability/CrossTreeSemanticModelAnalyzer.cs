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
///     A <c lang="csharp">SyntaxTree</c> read counts as a guard only when it takes part in a comparison
///     (<c lang="csharp">==</c>, <c lang="csharp">!=</c>, <c lang="csharp">is</c>, <c lang="csharp">Equals</c>,
///     <c lang="csharp">ReferenceEquals</c>) or a <c lang="csharp">GetSemanticModel</c> call, and a read on a
///     property chain of a syntax node, such as <c lang="csharp">context.Node.SyntaxTree</c>, does not count.
///     A <c lang="csharp">GetSyntax</c> result that only feeds a type or pattern test with no variable is not reported.
///     The rule also reports a <c lang="csharp">GetSyntax</c> call that supplies the location argument of
///     <c lang="csharp">Diagnostic.Create</c>, because that call rejects a location from a tree outside the
///     compilation. In that case a <c lang="csharp">Compilation.ContainsSyntaxTree</c> check also counts as a guard.
///     The code fix registers only when the loop uses the reference variable for nothing but
///     <c lang="csharp">GetSyntax</c>.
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

    private const string SyntaxNodeMetadataName = "Microsoft.CodeAnalysis.SyntaxNode";

    private const string LocalSymbolMetadataName = "Microsoft.CodeAnalysis.ILocalSymbol";

    private const string ParameterSymbolMetadataName = "Microsoft.CodeAnalysis.IParameterSymbol";

    private const string RangeVariableSymbolMetadataName = "Microsoft.CodeAnalysis.IRangeVariableSymbol";

    private const string GetSyntaxName = "GetSyntax";

    private const string DeclaringReferencesName = "DeclaringSyntaxReferences";

    private const string SyntaxTreeName = "SyntaxTree";

    private const string SemanticModelName = "SemanticModel";

    private const string DiagnosticMetadataName = "Microsoft.CodeAnalysis.Diagnostic";

    private const string DiagnosticCreateName = "Create";

    private const string ContainsSyntaxTreeName = "ContainsSyntaxTree";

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
        if (!SyntaxTokenScan.ContainsAny(context.Compilation, [GetSyntaxName], context.CancellationToken))
        {
            return;
        }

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
            AnalyzeReportSink(invocation, context, types);
            return;
        }

        var model = context.SemanticModel;
        var token = context.CancellationToken;
        if (FindSource(receiver, invocation, model, types, token) is not { } source
            || IsLocalKind(model.GetTypeInfo(source.SymbolExpression, token).Type, types)
            || IsOnlyInspected(invocation)
            || source.Loop is { } loop && !IsFirstCallInLoop(loop, invocation)
            || CollectModelExpressions(invocation, source.Loop, model, types, token) is not { Count: > 0 } models
            || ReadsSyntaxTree(invocation, model, types, false, token))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            invocation.GetLocation(),
            BuildProperties(source, models)));
    }

    private static void AnalyzeReportSink(
        InvocationExpressionSyntax invocation,
        SyntaxNodeAnalysisContext context,
        RoslynTypes types)
    {
        if (!IsReportSink(invocation, context, types))
        {
            return;
        }

        foreach (var call in invocation.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            if (GetReceiver(call) is not { } receiver || !IsGetSyntaxCall(call, context, types))
            {
                continue;
            }

            var model = context.SemanticModel;
            var token = context.CancellationToken;
            if (FindSource(receiver, call, model, types, token) is not { } source
                || IsLocalKind(model.GetTypeInfo(source.SymbolExpression, token).Type, types)
                || CollectModelExpressions(call, source.Loop, model, types, token) is { Count: > 0 }
                || ReadsSyntaxTree(call, model, types, true, token))
            {
                continue;
            }

            context.ReportDiagnostic(Diagnostic.Create(Rule, call.GetLocation()));
            return;
        }
    }

    private static bool IsReportSink(
        InvocationExpressionSyntax invocation,
        SyntaxNodeAnalysisContext context,
        RoslynTypes types)
    {
        return string.Equals(InvocationNames.GetName(invocation), DiagnosticCreateName, StringComparison.Ordinal)
               && context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is IMethodSymbol method
               && TypeSymbols.Matches(method.ContainingType, types.Diagnostic);
    }

    private static ImmutableDictionary<string, string?> BuildProperties(
        DeclarationSource source,
        List<ModelExpression> models)
    {
        if (source.Loop is not { } loop
            || models.Count is not 1
            || !models[0].InScopeAtLoop
            || !UsesVariableOnlyForGetSyntax(loop))
        {
            return [];
        }

        return ImmutableDictionary<string, string?>.Empty
            .Add(ModelExpressionKey, models[0].Text)
            .Add(ReferenceVariableKey, loop.Identifier.Text);
    }

    private static bool UsesVariableOnlyForGetSyntax(ForEachStatementSyntax loop)
    {
        return loop.Statement.DescendantNodes()
            .OfType<IdentifierNameSyntax>()
            .Where(name => string.Equals(name.Identifier.ValueText, loop.Identifier.ValueText, StringComparison.Ordinal))
            .All(static name => name.Parent is MemberAccessExpressionSyntax access
                         && access.Expression == name
                         && string.Equals(access.Name.Identifier.ValueText, GetSyntaxName, StringComparison.Ordinal));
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

    private static bool ContainsExpression(List<ModelExpression> expressions, string expression)
    {
        foreach (var known in expressions)
        {
            if (string.Equals(known.Text, expression, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static List<ModelExpression> CollectModelExpressions(
        SyntaxNode node,
        ForEachStatementSyntax? loop,
        SemanticModel model,
        RoslynTypes types,
        CancellationToken token)
    {
        var expressions = new List<ModelExpression>();
        foreach (var ancestor in node.Ancestors())
        {
            foreach (var parameter in GetParameters(ancestor))
            {
                var expression = model.GetDeclaredSymbol(parameter, token) is { } symbol
                    ? UsedModelExpression(ancestor, symbol, types)
                    : null;

                if (expression is not null && !ContainsExpression(expressions, expression))
                {
                    var inScopeAtLoop = loop is not null && ancestor.Span.Contains(loop.Span);
                    expressions.Add(new ModelExpression(expression, inScopeAtLoop));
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

    private static bool ReadsSyntaxTree(
        SyntaxNode node,
        SemanticModel model,
        RoslynTypes types,
        bool allowContainsSyntaxTree,
        CancellationToken token)
    {
        var type = node.Ancestors().OfType<TypeDeclarationSyntax>().FirstOrDefault();
        return type is not null
               && type.DescendantNodes().Any(candidate => IsTreeGuardRead(candidate, model, types, allowContainsSyntaxTree, token));
    }

    private static bool IsTreeGuardRead(
        SyntaxNode node,
        SemanticModel model,
        RoslynTypes types,
        bool allowContainsSyntaxTree,
        CancellationToken token)
    {
        if (!IsSyntaxTreeAccess(node))
        {
            return false;
        }

        var receiver = node switch
        {
            MemberAccessExpressionSyntax access => access.Expression,
            MemberBindingExpressionSyntax { Parent: ConditionalAccessExpressionSyntax conditional } => conditional.Expression,
            _ => null,
        };

        return IsComparedOrResolved(node, allowContainsSyntaxTree)
               && (receiver is null || !IsUnrelatedNodeRead(receiver, model, types, token));
    }

    private static bool IsComparedOrResolved(SyntaxNode node, bool allowContainsSyntaxTree)
    {
        var read = OutermostRead(node);
        return read.Parent switch
        {
            BinaryExpressionSyntax binary => binary.Kind() is SyntaxKind.EqualsExpression or SyntaxKind.NotEqualsExpression,
            IsPatternExpressionSyntax => true,
            MemberAccessExpressionSyntax access => access.Expression == read
                                                   && IsTreeComparisonName(access.Name.Identifier.ValueText, allowContainsSyntaxTree),
            ArgumentSyntax { Parent.Parent: InvocationExpressionSyntax call } =>
                InvocationNames.GetName(call) is { } name && IsTreeComparisonName(name, allowContainsSyntaxTree),
            _ => false,
        };
    }

    private static SyntaxNode OutermostRead(SyntaxNode node)
    {
        var read = node is MemberBindingExpressionSyntax { Parent: ConditionalAccessExpressionSyntax conditional }
            ? conditional
            : node;

        while (read.Parent is ParenthesizedExpressionSyntax parenthesized)
        {
            read = parenthesized;
        }

        return read;
    }

    private static bool IsTreeComparisonName(string name, bool allowContainsSyntaxTree)
    {
        return string.Equals(name, "Equals", StringComparison.Ordinal)
               || string.Equals(name, "ReferenceEquals", StringComparison.Ordinal)
               || string.Equals(name, "GetSemanticModel", StringComparison.Ordinal)
               || (allowContainsSyntaxTree && string.Equals(name, ContainsSyntaxTreeName, StringComparison.Ordinal));
    }

    private static bool IsOnlyInspected(InvocationExpressionSyntax invocation)
    {
        return (invocation.Parent is IsPatternExpressionSyntax pattern
                && !pattern.Pattern.DescendantNodesAndSelf().OfType<VariableDesignationSyntax>().Any())
               || (invocation.Parent is BinaryExpressionSyntax binary && binary.IsKind(SyntaxKind.IsExpression));
    }

    private static bool IsUnrelatedNodeRead(
        ExpressionSyntax receiver,
        SemanticModel model,
        RoslynTypes types,
        CancellationToken token)
    {
        return ExpressionUnwrapper.Parentheses(receiver) is MemberAccessExpressionSyntax
               && model.GetTypeInfo(receiver, token).Type is { } receiverType
               && TypeSymbols.DerivesFrom(receiverType, types.SyntaxNode)
               && !receiver.DescendantNodesAndSelf()
                   .OfType<InvocationExpressionSyntax>()
                   .Any(static call => GetReceiver(call) is not null);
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

    private sealed class ModelExpression
    {
        internal ModelExpression(string text, bool inScopeAtLoop)
        {
            Text = text;
            InScopeAtLoop = inScopeAtLoop;
        }

        internal string Text { get; }

        internal bool InScopeAtLoop { get; }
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
            INamedTypeSymbol syntaxNode,
            INamedTypeSymbol diagnostic,
            OptionalSymbols optional)
        {
            Symbol = symbol;
            SyntaxReference = syntaxReference;
            SemanticModel = semanticModel;
            SyntaxNode = syntaxNode;
            Diagnostic = diagnostic;
            LocalSymbol = optional.LocalSymbol;
            ParameterSymbol = optional.ParameterSymbol;
            RangeVariableSymbol = optional.RangeVariableSymbol;
        }

        internal INamedTypeSymbol Symbol { get; }

        internal INamedTypeSymbol SyntaxReference { get; }

        internal INamedTypeSymbol SemanticModel { get; }

        internal INamedTypeSymbol SyntaxNode { get; }

        internal INamedTypeSymbol Diagnostic { get; }

        internal INamedTypeSymbol? LocalSymbol { get; }

        internal INamedTypeSymbol? ParameterSymbol { get; }

        internal INamedTypeSymbol? RangeVariableSymbol { get; }

        internal static RoslynTypes? TryCreate(Compilation compilation)
        {
            var symbol = compilation.GetTypeByMetadataName(SymbolMetadataName);
            var syntaxReference = compilation.GetTypeByMetadataName(SyntaxReferenceMetadataName);
            var semanticModel = compilation.GetTypeByMetadataName(SemanticModelMetadataName);
            var syntaxNode = compilation.GetTypeByMetadataName(SyntaxNodeMetadataName);
            var diagnostic = compilation.GetTypeByMetadataName(DiagnosticMetadataName);

            return symbol is null || syntaxReference is null || semanticModel is null || syntaxNode is null
                   || diagnostic is null
                ? null
                : new RoslynTypes(
                    symbol,
                    syntaxReference,
                    semanticModel,
                    syntaxNode,
                    diagnostic,
                    new OptionalSymbols(
                        compilation.GetTypeByMetadataName(LocalSymbolMetadataName),
                        compilation.GetTypeByMetadataName(ParameterSymbolMetadataName),
                        compilation.GetTypeByMetadataName(RangeVariableSymbolMetadataName)));
        }

        private sealed class OptionalSymbols
        {
            internal OptionalSymbols(
                INamedTypeSymbol? localSymbol,
                INamedTypeSymbol? parameterSymbol,
                INamedTypeSymbol? rangeVariableSymbol)
            {
                LocalSymbol = localSymbol;
                ParameterSymbol = parameterSymbol;
                RangeVariableSymbol = rangeVariableSymbol;
            }

            internal INamedTypeSymbol? LocalSymbol { get; }

            internal INamedTypeSymbol? ParameterSymbol { get; }

            internal INamedTypeSymbol? RangeVariableSymbol { get; }
        }
    }
}
