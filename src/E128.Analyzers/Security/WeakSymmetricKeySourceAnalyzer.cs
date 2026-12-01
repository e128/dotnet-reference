using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Security;

/// <summary>
///     E128268: A symmetric algorithm key is set from a text encoding. The key carries the
///     low entropy and the structure of the source text, with no salt and no work factor.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class WeakSymmetricKeySourceAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128268";

    private const string SymmetricAlgorithmMetadataName = "System.Security.Cryptography.SymmetricAlgorithm";

    private const string EncodingMetadataName = "System.Text.Encoding";

    private const string KeyPropertyName = "Key";

    private const string GetBytesName = "GetBytes";

    private const string CreateEncryptorName = "CreateEncryptor";

    private const string CreateDecryptorName = "CreateDecryptor";

    private const string KeyParameterName = "rgbKey";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Symmetric key is set from a text encoding",
        "Symmetric key is set from '{0}': use a random generator or a key derivation function",
        "E128-Security",
        DiagnosticSeverity.Warning,
        true,
        "A text encoding carries the low entropy and the structure of the source text, with no salt and no work factor. Use a random generator or a key derivation function.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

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
            var symmetricAlgorithm = start.Compilation.GetTypeByMetadataName(SymmetricAlgorithmMetadataName);
            var encoding = start.Compilation.GetTypeByMetadataName(EncodingMetadataName);

            if (symmetricAlgorithm is null || encoding is null)
            {
                return;
            }

            start.RegisterSyntaxNodeAction(
                node => AnalyzeAssignment(node, symmetricAlgorithm, encoding),
                SyntaxKind.SimpleAssignmentExpression);

            start.RegisterSyntaxNodeAction(
                node => AnalyzeInvocation(node, symmetricAlgorithm, encoding),
                SyntaxKind.InvocationExpression);
        });
    }

    private static void AnalyzeAssignment(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol symmetricAlgorithm,
        INamedTypeSymbol encoding)
    {
        if (context.Node is not AssignmentExpressionSyntax assignment
            || context.SemanticModel.GetSymbolInfo(assignment.Left, context.CancellationToken).Symbol is not IPropertySymbol property
            || !string.Equals(property.Name, KeyPropertyName, StringComparison.Ordinal)
            || !TypeSymbols.DerivesFrom(property.ContainingType, symmetricAlgorithm)
            || !TryGetEncodingSource(assignment.Right, context, encoding, out var source))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, assignment.GetLocation(), source));
    }

    private static void AnalyzeInvocation(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol symmetricAlgorithm,
        INamedTypeSymbol encoding)
    {
        if (context.Node is not InvocationExpressionSyntax invocation
            || context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol method
            || !IsTransformFactory(method)
            || !TypeSymbols.DerivesFrom(method.ContainingType, symmetricAlgorithm)
            || KeyArgument(invocation) is not { } key
            || !TryGetEncodingSource(key.Expression, context, encoding, out var source))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.GetLocation(), source));
    }

    private static bool IsTransformFactory(IMethodSymbol method)
    {
        return string.Equals(method.Name, CreateEncryptorName, StringComparison.Ordinal)
               || string.Equals(method.Name, CreateDecryptorName, StringComparison.Ordinal);
    }

    private static ArgumentSyntax? KeyArgument(InvocationExpressionSyntax invocation)
    {
        var arguments = invocation.ArgumentList.Arguments;

        return arguments.FirstOrDefault(static argument => string.Equals(
                   argument.NameColon?.Name.Identifier.ValueText,
                   KeyParameterName,
                   StringComparison.Ordinal))
               ?? (arguments.Count > 0 && arguments[0].NameColon is null ? arguments[0] : null);
    }

    private static bool TryGetEncodingSource(
        ExpressionSyntax expression,
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol encoding,
        out string source)
    {
        source = string.Empty;

        if (ResolveStagedLocal(expression, context) is not InvocationExpressionSyntax
            {
                Expression: MemberAccessExpressionSyntax
                {
                    Name.Identifier.ValueText: GetBytesName
                } getBytes
            }
            || !TypeSymbols.DerivesFrom(
                context.SemanticModel.GetTypeInfo(getBytes.Expression, context.CancellationToken).Type,
                encoding))
        {
            return false;
        }

        source = getBytes.Expression.ToString();
        return true;
    }

    private static ExpressionSyntax ResolveStagedLocal(
        ExpressionSyntax expression,
        SyntaxNodeAnalysisContext context)
    {
        if (ExpressionUnwrapper.Parentheses(expression) is not IdentifierNameSyntax identifier
            || context.SemanticModel.GetSymbolInfo(identifier, context.CancellationToken).Symbol is not ILocalSymbol local)
        {
            return expression;
        }

        foreach (var reference in local.DeclaringSyntaxReferences)
        {
            if (ReferenceEquals(reference.SyntaxTree, expression.SyntaxTree)
                && reference.GetSyntax(context.CancellationToken) is VariableDeclaratorSyntax { Initializer.Value: { } initializer })
            {
                return initializer;
            }
        }

        return expression;
    }
}
