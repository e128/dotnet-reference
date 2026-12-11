using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Design;

/// <summary>
///     E128338: Configuration is read outside the composition root. Ported from
///     Meridian.Analyzer MER0007.
/// </summary>
/// <remarks>
///     A configuration read in a service hides a dependency and blocks a test override.
///     Program, Startup, and a type whose name ends with Configuration or OptionsSetup are
///     the designated composition points and stay silent. A method that names an
///     IConfiguration parameter receives the configuration through an explicit handoff and
///     stays silent, which covers the registration pattern
///     <c lang="csharp">AddXxx(this IServiceCollection, IConfiguration)</c>.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class RawConfigurationReadAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128338";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Configuration read outside the composition root",
        "Read configuration at the composition root and pass a bound options value",
        "E128-Design",
        DiagnosticSeverity.Warning,
        true,
        "A service that reads IConfiguration hides a dependency and cannot be tested with a fake.");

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

        context.RegisterCompilationStartAction(static start =>
        {
            var configurationType = start.Compilation.GetTypeByMetadataName(
                "Microsoft.Extensions.Configuration.IConfiguration");
            if (configurationType is null)
            {
                return;
            }

            start.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeExpression(nodeContext, configurationType),
                SyntaxKind.ElementAccessExpression,
                SyntaxKind.SimpleMemberAccessExpression);
        });
    }

    private static void AnalyzeExpression(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol configurationType)
    {
        var node = context.Node;
        var expression = node switch
        {
            ElementAccessExpressionSyntax element => element.Expression,
            MemberAccessExpressionSyntax member => member.Expression,
            _ => null
        };

        if (expression is null
            || context.SemanticModel.GetTypeInfo(expression, context.CancellationToken).Type is not INamedTypeSymbol receiver
            || !SymbolEqualityComparer.Default.Equals(receiver, configurationType)
            || IsCompositionRoot(node)
            || IsParameterHandoff(node, configurationType, context)
            || IsTestMethod(node, context))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, node.GetLocation()));
    }

    /// <summary>
    ///     A test method is the composition root of the assertion. A binding test must read
    ///     the configuration it asserts on, so a method that carries a test attribute stays
    ///     silent. The attribute class name ends with Fact, Theory, or Test.
    /// </summary>
    private static bool IsTestMethod(SyntaxNode node, SyntaxNodeAnalysisContext context)
    {
        foreach (var ancestor in node.Ancestors())
        {
            if (ancestor is not MethodDeclarationSyntax method)
            {
                continue;
            }

            return HasTestAttribute(method, context);
        }

        return false;
    }

    private static bool HasTestAttribute(MethodDeclarationSyntax method, SyntaxNodeAnalysisContext context)
    {
        foreach (var attributeList in method.AttributeLists)
        {
            foreach (var attribute in attributeList.Attributes)
            {
                if (context.SemanticModel.GetSymbolInfo(attribute, context.CancellationToken).Symbol is IMethodSymbol attributeConstructor
                    && IsTestAttributeName(attributeConstructor.ContainingType.Name))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool IsTestAttributeName(string name)
    {
        var trimmed = name.EndsWith("Attribute", StringComparison.Ordinal)
            ? name.Substring(0, name.Length - "Attribute".Length)
            : name;
        return string.Equals(trimmed, "Fact", StringComparison.Ordinal)
               || string.Equals(trimmed, "Theory", StringComparison.Ordinal)
               || trimmed.EndsWith("Test", StringComparison.Ordinal)
               || trimmed.EndsWith("TestCase", StringComparison.Ordinal)
               || trimmed.EndsWith("TestMethod", StringComparison.Ordinal);
    }

    /// <summary>
    ///     A method whose parameter list names IConfiguration receives the configuration
    ///     through an explicit handoff. The caller made the read visible, so the read stays
    ///     silent. This covers the standard registration pattern
    ///     <c lang="csharp">AddXxx(this IServiceCollection, IConfiguration)</c>.
    /// </summary>
    private static bool IsParameterHandoff(
        SyntaxNode node,
        INamedTypeSymbol configurationType,
        SyntaxNodeAnalysisContext context)
    {
        foreach (var ancestor in node.Ancestors())
        {
            switch (ancestor)
            {
                case MethodDeclarationSyntax method:
                    return DeclaresConfigurationParameter(method.ParameterList, configurationType, context);
                case LocalFunctionStatementSyntax localFunction:
                    return DeclaresConfigurationParameter(localFunction.ParameterList, configurationType, context);
                case TypeDeclarationSyntax:
                case NamespaceDeclarationSyntax:
                case FileScopedNamespaceDeclarationSyntax:
                    return false;
                case SimpleLambdaExpressionSyntax simpleLambda:
                    if (IsConfigurationType(simpleLambda.Parameter.Type, configurationType, context))
                    {
                        return true;
                    }

                    break;
                case ParenthesizedLambdaExpressionSyntax parenthesizedLambda:
                    if (DeclaresConfigurationParameter(parenthesizedLambda.ParameterList, configurationType, context))
                    {
                        return true;
                    }

                    break;
                case AnonymousMethodExpressionSyntax anonymousMethod:
                    if (DeclaresConfigurationParameter(anonymousMethod.ParameterList, configurationType, context))
                    {
                        return true;
                    }

                    break;
                default:
                    continue;
            }
        }

        return false;
    }

    private static bool DeclaresConfigurationParameter(
        ParameterListSyntax? parameterList,
        INamedTypeSymbol configurationType,
        SyntaxNodeAnalysisContext context)
    {
        if (parameterList is null)
        {
            return false;
        }

        foreach (var parameter in parameterList.Parameters)
        {
            if (IsConfigurationType(parameter.Type, configurationType, context))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsConfigurationType(
        TypeSyntax? type,
        INamedTypeSymbol configurationType,
        SyntaxNodeAnalysisContext context)
    {
        if (type is null)
        {
            return false;
        }

        return context.SemanticModel.GetTypeInfo(type, context.CancellationToken).Type is INamedTypeSymbol parameterType
               && SymbolEqualityComparer.Default.Equals(parameterType, configurationType);
    }

    private static bool IsCompositionRoot(SyntaxNode node)
    {
        foreach (var ancestor in node.Ancestors())
        {
            if (ancestor is TypeDeclarationSyntax type)
            {
                var name = type.Identifier.ValueText;
                return string.Equals(name, "Program", StringComparison.Ordinal)
                    || string.Equals(name, "Startup", StringComparison.Ordinal)
                    || name.EndsWith("Configuration", StringComparison.Ordinal)
                    || name.EndsWith("OptionsSetup", StringComparison.Ordinal);
            }
        }

        return false;
    }
}
