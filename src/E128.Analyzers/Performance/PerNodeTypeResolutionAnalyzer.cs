using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Performance;

/// <summary>
///     E128377: Reports a <c lang="csharp">Compilation.GetTypeByMetadataName</c> or
///     <c lang="csharp">GetTypesByMetadataName</c> call, or a call to a helper that makes one, inside a
///     method, local function, or lambda that receives a per-node analysis context. The lookup then runs
///     for every node, symbol, operation, or syntax tree instead of once per compilation.
/// </summary>
/// <remarks>
///     A per-node context is <c lang="csharp">SyntaxNodeAnalysisContext</c>,
///     <c lang="csharp">OperationAnalysisContext</c>, <c lang="csharp">SymbolAnalysisContext</c>, or
///     <c lang="csharp">SyntaxTreeAnalysisContext</c>. The nearest enclosing function that takes a
///     per-node context or a compilation-level context decides. A call in a function that takes
///     <c lang="csharp">CompilationStartAnalysisContext</c> or
///     <c lang="csharp">CompilationAnalysisContext</c> stays silent, and so does a lookup captured into a
///     local before the action registration. A helper counts when its method body sits in the same
///     syntax tree as the call and makes a lookup directly.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PerNodeTypeResolutionAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128377";

    private const string CompilationMetadataName = "Microsoft.CodeAnalysis.Compilation";

    private const string GetTypeName = "GetTypeByMetadataName";

    private const string GetTypesName = "GetTypesByMetadataName";

    private static readonly string[] PerNodeContextNames =
    [
        "Microsoft.CodeAnalysis.Diagnostics.SyntaxNodeAnalysisContext",
        "Microsoft.CodeAnalysis.Diagnostics.OperationAnalysisContext",
        "Microsoft.CodeAnalysis.Diagnostics.SymbolAnalysisContext",
        "Microsoft.CodeAnalysis.Diagnostics.SyntaxTreeAnalysisContext",
    ];

    private static readonly string[] CompilationContextNames =
    [
        "Microsoft.CodeAnalysis.Diagnostics.CompilationStartAnalysisContext",
        "Microsoft.CodeAnalysis.Diagnostics.CompilationAnalysisContext",
    ];

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Type resolution runs for every node",
        "Type resolution runs inside a per-node action; resolve the type once in a compilation-start action",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true,
        "A metadata name lookup walks the references of the compilation. Inside a per-node action it runs " +
        "once for every node, symbol, operation, or syntax tree. Resolve the type in a compilation-start " +
        "action and capture the result in a local that the per-node action reads.");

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
        if (!SyntaxTokenScan.ContainsAny(
                context.Compilation,
                [GetTypeName, GetTypesName],
                context.CancellationToken))
        {
            return;
        }

        var types = ContextTypes.TryCreate(context.Compilation);
        if (types is null)
        {
            return;
        }

        var helperCache = new ConcurrentDictionary<ISymbol, bool>(SymbolEqualityComparer.Default);
        context.RegisterSyntaxNodeAction(
            nodeContext => AnalyzeInvocation(nodeContext, types, helperCache),
            SyntaxKind.InvocationExpression);
    }

    private static void AnalyzeInvocation(
        SyntaxNodeAnalysisContext context,
        ContextTypes types,
        ConcurrentDictionary<ISymbol, bool> helperCache)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        var model = context.SemanticModel;
        var token = context.CancellationToken;
        if (model.GetSymbolInfo(invocation, token).Symbol is not IMethodSymbol method
            || (!IsResolutionCall(method, types) && !IsResolvingHelper(method, types, model, helperCache, token))
            || FindScope(invocation, model, types, token) is not true)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.GetLocation()));
    }

    private static bool IsResolutionCall(IMethodSymbol method, ContextTypes types)
    {
        return (string.Equals(method.Name, GetTypeName, StringComparison.Ordinal)
                || string.Equals(method.Name, GetTypesName, StringComparison.Ordinal))
               && TypeSymbols.IsOrDerivesFrom(method.ContainingType, types.CompilationType);
    }

    private static bool IsResolvingHelper(
        IMethodSymbol method,
        ContextTypes types,
        SemanticModel model,
        ConcurrentDictionary<ISymbol, bool> helperCache,
        CancellationToken token)
    {
        var definition = method.OriginalDefinition;
        if (!definition.DeclaringSyntaxReferences.Any(reference => reference.SyntaxTree == model.SyntaxTree))
        {
            return false;
        }

        return helperCache.GetOrAdd(definition, key => MakesResolutionCall((IMethodSymbol)key, types, model, token));
    }

    private static bool MakesResolutionCall(
        IMethodSymbol helper,
        ContextTypes types,
        SemanticModel model,
        CancellationToken token)
    {
        if (types.HasPerNodeParameter(helper))
        {
            return false;
        }

        foreach (var reference in helper.DeclaringSyntaxReferences)
        {
            var body = reference.GetSyntax(token);
            if (reference.SyntaxTree != model.SyntaxTree
                || body is not (MethodDeclarationSyntax or LocalFunctionStatementSyntax))
            {
                continue;
            }

            foreach (var call in body.DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                if (IsResolutionName(call)
                    && model.GetSymbolInfo(call, token).Symbol is IMethodSymbol callee
                    && IsResolutionCall(callee, types))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool IsResolutionName(InvocationExpressionSyntax call)
    {
        var name = call.Expression switch
        {
            MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
            MemberBindingExpressionSyntax binding => binding.Name.Identifier.ValueText,
            _ => null,
        };

        return string.Equals(name, GetTypeName, StringComparison.Ordinal)
               || string.Equals(name, GetTypesName, StringComparison.Ordinal);
    }

    private static bool? FindScope(
        SyntaxNode node,
        SemanticModel model,
        ContextTypes types,
        CancellationToken token)
    {
        foreach (var ancestor in node.Ancestors())
        {
            var sawCompilationContext = false;
            foreach (var parameter in GetParameters(ancestor))
            {
                if (model.GetDeclaredSymbol(parameter, token) is not { } symbol)
                {
                    continue;
                }

                if (types.IsPerNodeContext(symbol.Type))
                {
                    return true;
                }

                sawCompilationContext |= types.IsCompilationContext(symbol.Type);
            }

            if (sawCompilationContext)
            {
                return false;
            }
        }

        return null;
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

    private sealed class ContextTypes
    {
        private readonly ImmutableArray<INamedTypeSymbol> _perNode;

        private readonly ImmutableArray<INamedTypeSymbol> _compilationLevel;

        private ContextTypes(
            INamedTypeSymbol compilation,
            ImmutableArray<INamedTypeSymbol> perNode,
            ImmutableArray<INamedTypeSymbol> compilationLevel)
        {
            CompilationType = compilation;
            _perNode = perNode;
            _compilationLevel = compilationLevel;
        }

        internal INamedTypeSymbol CompilationType { get; }

        internal static ContextTypes? TryCreate(Compilation compilation)
        {
            var compilationType = compilation.GetTypeByMetadataName(CompilationMetadataName);
            var perNode = Resolve(compilation, PerNodeContextNames);
            if (compilationType is null || perNode.IsEmpty)
            {
                return null;
            }

            return new ContextTypes(compilationType, perNode, Resolve(compilation, CompilationContextNames));
        }

        internal bool IsPerNodeContext(ITypeSymbol type)
        {
            return Contains(_perNode, type);
        }

        internal bool IsCompilationContext(ITypeSymbol type)
        {
            return Contains(_compilationLevel, type);
        }

        internal bool HasPerNodeParameter(IMethodSymbol method)
        {
            foreach (var parameter in method.Parameters)
            {
                if (IsPerNodeContext(parameter.Type))
                {
                    return true;
                }
            }

            return false;
        }

        private static ImmutableArray<INamedTypeSymbol> Resolve(Compilation compilation, IEnumerable<string> names)
        {
            var builder = ImmutableArray.CreateBuilder<INamedTypeSymbol>();
            foreach (var name in names)
            {
                if (compilation.GetTypeByMetadataName(name) is { } type)
                {
                    builder.Add(type);
                }
            }

            return builder.ToImmutable();
        }

        private static bool Contains(ImmutableArray<INamedTypeSymbol> candidates, ITypeSymbol type)
        {
            foreach (var candidate in candidates)
            {
                if (TypeSymbols.Matches(type, candidate))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
