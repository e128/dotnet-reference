using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Design;

/// <summary>
///     E128343: A controller or authentication handler holds mutable static state. Ported
///     from Meridian.Analyzer MER0011.
/// </summary>
/// <remarks>
///     A controller instance serves one request. A static field is shared by every request
///     and every user. The rule reads a ControllerBase descendant and a type named with the
///     Handler suffix.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ControllerStaticMutableStateAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128343";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Mutable static state in a controller or authentication handler",
        "Static mutable state is shared across requests",
        "E128-Design",
        DiagnosticSeverity.Warning,
        true,
        "Keep request state in an instance field or a scoped service.");

    private static readonly ImmutableHashSet<string> MutableCollectionNames = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "System.Collections.Generic.List<T>",
        "System.Collections.Generic.Dictionary<TKey, TValue>",
        "System.Collections.Generic.HashSet<T>",
        "System.Collections.Generic.Queue<T>",
        "System.Collections.Generic.Stack<T>");

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    /// <inheritdoc />
    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeType, SyntaxKind.ClassDeclaration);
    }

    private static void AnalyzeType(SyntaxNodeAnalysisContext context)
    {
        var declaration = (ClassDeclarationSyntax)context.Node;
        if (!IsControllerOrHandler(declaration, context))
        {
            return;
        }

        foreach (var field in declaration.Members.OfType<FieldDeclarationSyntax>())
        {
            if (!field.Modifiers.Any(SyntaxKind.StaticKeyword))
            {
                continue;
            }

            if (field.Modifiers.Any(SyntaxKind.ConstKeyword))
            {
                continue;
            }

            foreach (var variable in field.Declaration.Variables)
            {
                if (!field.Modifiers.Any(SyntaxKind.ReadOnlyKeyword)
                    || IsMutableCollection(field.Declaration.Type, context))
                {
                    context.ReportDiagnostic(Diagnostic.Create(Rule, variable.Identifier.GetLocation()));
                }
            }
        }
    }

    private static bool IsControllerOrHandler(
        ClassDeclarationSyntax declaration,
        SyntaxNodeAnalysisContext context)
    {
        if (declaration.Identifier.ValueText.EndsWith("Handler", StringComparison.Ordinal))
        {
            return true;
        }

        if (context.SemanticModel.GetDeclaredSymbol(declaration, context.CancellationToken) is not INamedTypeSymbol type)
        {
            return false;
        }

        for (var baseType = type.BaseType; baseType is not null; baseType = baseType.BaseType)
        {
            if (string.Equals(baseType.Name, "ControllerBase", StringComparison.Ordinal)
                || string.Equals(baseType.Name, "Controller", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsMutableCollection(
        TypeSyntax type,
        SyntaxNodeAnalysisContext context)
    {
        if (type is ArrayTypeSyntax)
        {
            return true;
        }

        if (context.SemanticModel.GetTypeInfo(type, context.CancellationToken).Type is not INamedTypeSymbol named
            || !named.IsGenericType)
        {
            return false;
        }

        return MutableCollectionNames.Contains(named.OriginalDefinition.ToDisplayString());
    }
}
