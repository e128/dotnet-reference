using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Performance;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class LargeStructByValueAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128217";

    private const int MinByValueSize = 16;

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Large struct passed or returned by value",
        "Large struct '{0}' (at least {1} bytes) is passed or returned by value: {2} — use 'in', a reference type, or a reference return",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true,
        "A large struct passed or returned by value copies its fields and can spill registers. " +
        "Pass it by 'in', use a reference type, or return by reference.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterCompilationStartAction(static startContext =>
        {
            var inlineArray = startContext.Compilation.GetTypeByMetadataName(
                "System.Runtime.CompilerServices.InlineArrayAttribute");

            startContext.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeParameter(nodeContext, inlineArray),
                SyntaxKind.Parameter);
            startContext.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeReturn(nodeContext, inlineArray),
                SyntaxKind.MethodDeclaration);
        });
    }

    private static void AnalyzeParameter(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol? inlineArray)
    {
        var parameter = (ParameterSyntax)context.Node;
        if (parameter.Type is null || HasByReferenceModifier(parameter))
        {
            return;
        }

        var type = context.SemanticModel.GetTypeInfo(parameter.Type, context.CancellationToken).Type;
        if (type is null || LargeStructSize.GetMeasurableStruct(type) is not { } named)
        {
            return;
        }

        var size = LargeStructSize.GetSize(named, inlineArray);
        if (size < MinByValueSize || !IsFlaggedOwner(parameter, context))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            parameter.GetLocation(),
            named.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
            size,
            $"parameter '{parameter.Identifier.ValueText}'"));
    }

    private static void AnalyzeReturn(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol? inlineArray)
    {
        var method = (MethodDeclarationSyntax)context.Node;
        if (method.ReturnType is RefTypeSyntax
            || !IsFlaggedOwner(method, context))
        {
            return;
        }

        var type = context.SemanticModel.GetTypeInfo(method.ReturnType, context.CancellationToken).Type;
        if (type is null
            || type.SpecialType is SpecialType.System_Void
            || LargeStructSize.GetMeasurableStruct(type) is not { } named)
        {
            return;
        }

        var size = LargeStructSize.GetSize(named, inlineArray);
        if (size < MinByValueSize
            || (!LargeStructSize.IsKnownMetadataType(named) && !IsHotReturnHelper(method)))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            method.ReturnType.GetLocation(),
            named.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
            size,
            "return value"));
    }

    private static bool IsHotReturnHelper(MethodDeclarationSyntax method)
    {
        return method.ExpressionBody is not null
               || method.Body is { Statements.Count: 1 };
    }

    private static bool HasByReferenceModifier(ParameterSyntax parameter)
    {
        foreach (var modifier in parameter.Modifiers)
        {
            if (modifier.IsKind(SyntaxKind.InKeyword)
                || modifier.IsKind(SyntaxKind.RefKeyword)
                || modifier.IsKind(SyntaxKind.OutKeyword)
                || modifier.IsKind(SyntaxKind.ParamsKeyword)
                || modifier.IsKind(SyntaxKind.ThisKeyword))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsFlaggedOwner(ParameterSyntax parameter, SyntaxNodeAnalysisContext context)
    {
        return parameter.Parent?.Parent is BaseMethodDeclarationSyntax owner
               && IsFlaggedOwner(owner, context);
    }

    private static bool IsFlaggedOwner(BaseMethodDeclarationSyntax owner, SyntaxNodeAnalysisContext context)
    {
        if (owner is not MethodDeclarationSyntax method)
        {
            return true;
        }

        if (method.Parent is InterfaceDeclarationSyntax
            || method.Modifiers.Any(SyntaxKind.OverrideKeyword)
            || method.ExplicitInterfaceSpecifier is not null)
        {
            return false;
        }

        if (method.Modifiers.Any(SyntaxKind.AsyncKeyword) || ContainsYield(method))
        {
            return false;
        }

        var symbol = context.SemanticModel.GetDeclaredSymbol(method, context.CancellationToken);
        return symbol is not IMethodSymbol methodSymbol || !InterfaceMembers.ImplementsMember(methodSymbol);
    }

    private static bool ContainsYield(MethodDeclarationSyntax method)
    {
        var nodes = method.DescendantNodes(
            static node => node is not (LocalFunctionStatementSyntax or AnonymousFunctionExpressionSyntax));

        foreach (var node in nodes)
        {
            if (node is YieldStatementSyntax)
            {
                return true;
            }
        }

        return false;
    }
}
