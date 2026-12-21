using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Performance;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class BenchmarkConstructorSetupAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128425";

    private const string BenchmarkAttributeMetadataName = "BenchmarkDotNet.Attributes.BenchmarkAttribute";

    private const int MaxCallDepth = 3;

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Benchmark constructs a target with side-effecting setup",
        "Benchmark method constructs '{0}' whose constructor runs process or file setup; move construction into a fixture setup method",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true);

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
        var benchmarkAttribute = context.Compilation.GetTypeByMetadataName(BenchmarkAttributeMetadataName);
        if (benchmarkAttribute is null)
        {
            return;
        }

        context.RegisterSyntaxNodeAction(
            nodeContext => AnalyzeMethod(nodeContext, benchmarkAttribute),
            SyntaxKind.MethodDeclaration);
    }

    private static void AnalyzeMethod(SyntaxNodeAnalysisContext context, INamedTypeSymbol benchmarkAttribute)
    {
        var method = (MethodDeclarationSyntax)context.Node;
        var model = context.SemanticModel;
        var token = context.CancellationToken;
        if (!HasBenchmarkAttribute(method, model, benchmarkAttribute, token)
            || GetBenchmarkBody(method) is not { } body)
        {
            return;
        }

        foreach (var creation in TopLevelNodes(body).OfType<BaseObjectCreationExpressionSyntax>())
        {
            AnalyzeCreation(context, creation, model, token);
        }
    }

    private static SyntaxNode? GetBenchmarkBody(MethodDeclarationSyntax method)
    {
        return method.Body ?? (SyntaxNode?)method.ExpressionBody?.Expression;
    }

    private static IEnumerable<SyntaxNode> TopLevelNodes(SyntaxNode body)
    {
        return body.DescendantNodesAndSelf(
            static node => node is not (AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax));
    }

    private static bool HasBenchmarkAttribute(
        MethodDeclarationSyntax method,
        SemanticModel model,
        INamedTypeSymbol benchmarkAttribute,
        CancellationToken cancellationToken)
    {
        foreach (var attribute in method.AttributeLists.SelectMany(static list => list.Attributes))
        {
            if (model.GetSymbolInfo(attribute, cancellationToken).Symbol is IMethodSymbol constructor
                && TypeSymbols.DerivesFrom(constructor.ContainingType, benchmarkAttribute))
            {
                return true;
            }
        }

        return false;
    }

    private static void AnalyzeCreation(
        SyntaxNodeAnalysisContext context,
        BaseObjectCreationExpressionSyntax creation,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        if (model.GetTypeInfo(creation, cancellationToken).Type is not INamedTypeSymbol type
            || !IsSourceDeclared(type)
            || model.GetSymbolInfo(creation, cancellationToken).Symbol is not IMethodSymbol constructor
            || !ConstructorRunsSideEffect(
                constructor,
                MaxCallDepth,
                model,
                new HashSet<IMethodSymbol>(SymbolEqualityComparer.Default),
                cancellationToken))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, creation.GetLocation(), type.Name));
    }

    private static bool IsSourceDeclared(INamedTypeSymbol type)
    {
        foreach (var location in type.Locations)
        {
            if (location.IsInSource)
            {
                return true;
            }
        }

        return false;
    }

    private static bool ConstructorRunsSideEffect(
        IMethodSymbol constructor,
        int depth,
        SemanticModel model,
        HashSet<IMethodSymbol> visited,
        CancellationToken cancellationToken)
    {
        if (depth is 0 || !visited.Add(constructor))
        {
            return false;
        }

        foreach (var reference in constructor.DeclaringSyntaxReferences)
        {
            if (reference.SyntaxTree != model.SyntaxTree
                || reference.GetSyntax(cancellationToken) is not ConstructorDeclarationSyntax declaration)
            {
                continue;
            }

            if (DeclarationRunsSideEffect(declaration, constructor, depth, model, visited, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    private static bool DeclarationRunsSideEffect(
        ConstructorDeclarationSyntax declaration,
        IMethodSymbol constructor,
        int depth,
        SemanticModel model,
        HashSet<IMethodSymbol> visited,
        CancellationToken cancellationToken)
    {
        if (declaration.Initializer is { } initializer
            && ChainedConstructor(initializer, constructor, model, cancellationToken) is { } chained
            && ConstructorRunsSideEffect(chained, depth - 1, model, visited, cancellationToken))
        {
            return true;
        }

        var body = declaration.Body ?? (SyntaxNode?)declaration.ExpressionBody?.Expression;
        return body is not null
               && BodyRunsSideEffect(body, constructor.ContainingType, depth, model, visited, cancellationToken);
    }

    private static IMethodSymbol? ChainedConstructor(
        ConstructorInitializerSyntax initializer,
        IMethodSymbol constructor,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        return model.GetSymbolInfo(initializer, cancellationToken).Symbol is IMethodSymbol target
               && SymbolEqualityComparer.Default.Equals(target.ContainingType, constructor.ContainingType)
            ? target
            : null;
    }

    private static bool BodyRunsSideEffect(
        SyntaxNode body,
        INamedTypeSymbol ownerType,
        int depth,
        SemanticModel model,
        HashSet<IMethodSymbol> visited,
        CancellationToken cancellationToken)
    {
        foreach (var node in TopLevelNodes(body))
        {
            if (node is InvocationExpressionSyntax invocation
                && InvocationRunsSideEffect(invocation, ownerType, depth, model, visited, cancellationToken))
            {
                return true;
            }

            if (node is BaseObjectCreationExpressionSyntax creation
                && IsFileIoType(model.GetTypeInfo(creation, cancellationToken).Type))
            {
                return true;
            }
        }

        return false;
    }

    private static bool InvocationRunsSideEffect(
        InvocationExpressionSyntax invocation,
        INamedTypeSymbol ownerType,
        int depth,
        SemanticModel model,
        HashSet<IMethodSymbol> visited,
        CancellationToken cancellationToken)
    {
        if (model.GetSymbolInfo(invocation, cancellationToken).Symbol is not IMethodSymbol method)
        {
            return false;
        }

        if (IsSideEffectMethod(method))
        {
            return true;
        }

        return depth > 1
               && SymbolEqualityComparer.Default.Equals(method.ContainingType, ownerType)
               && method.MethodKind is MethodKind.Ordinary
               && MethodRunsSideEffect(method, depth - 1, model, visited, cancellationToken);
    }

    private static bool MethodRunsSideEffect(
        IMethodSymbol method,
        int depth,
        SemanticModel model,
        HashSet<IMethodSymbol> visited,
        CancellationToken cancellationToken)
    {
        if (depth is 0 || !visited.Add(method))
        {
            return false;
        }

        foreach (var reference in method.DeclaringSyntaxReferences)
        {
            if (reference.SyntaxTree != model.SyntaxTree
                || reference.GetSyntax(cancellationToken) is not MethodDeclarationSyntax declaration)
            {
                continue;
            }

            var body = declaration.Body ?? (SyntaxNode?)declaration.ExpressionBody?.Expression;
            if (body is not null
                && BodyRunsSideEffect(body, method.ContainingType, depth, model, visited, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsSideEffectMethod(IMethodSymbol method)
    {
        return (TypeSymbols.IsNamed(method.ContainingType, "Process", "System.Diagnostics")
                && string.Equals(method.Name, "Start", StringComparison.Ordinal))
               || IsFileIoType(method.ContainingType);
    }

    private static bool IsFileIoType(ITypeSymbol? type)
    {
        return TypeSymbols.IsNamed(type, "File", "System.IO")
               || TypeSymbols.IsNamed(type, "Directory", "System.IO")
               || TypeSymbols.IsNamed(type, "FileInfo", "System.IO")
               || TypeSymbols.IsNamed(type, "DirectoryInfo", "System.IO")
               || TypeSymbols.IsNamed(type, "FileStream", "System.IO")
               || TypeSymbols.IsNamed(type, "StreamReader", "System.IO")
               || TypeSymbols.IsNamed(type, "StreamWriter", "System.IO");
    }
}
