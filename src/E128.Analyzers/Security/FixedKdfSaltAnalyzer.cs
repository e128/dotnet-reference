using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Security;

/// <summary>
///     E128349: Reports a salt that is the same on every call to a framework
///     <c lang="csharp">Rfc2898DeriveBytes</c> constructor or to
///     <c lang="csharp">Rfc2898DeriveBytes.Pbkdf2</c>.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class FixedKdfSaltAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128349";

    private const string KdfMetadataName = "System.Security.Cryptography.Rfc2898DeriveBytes";

    private const string SaltParameterName = "salt";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Fixed salt in password-based key derivation",
        "A fixed salt in {0} makes the derived key the same on every call",
        "E128-Security",
        DiagnosticSeverity.Warning,
        true,
        "A fixed salt lets an attacker reuse one precomputed table across every password. " +
        "Generate a random salt per password and store it beside the derived key.");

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
            if (startContext.Compilation.GetTypeByMetadataName(KdfMetadataName) is not { } kdf)
            {
                return;
            }

            startContext.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeCreation(nodeContext, kdf),
                SyntaxKind.ObjectCreationExpression);
            startContext.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeInvocation(nodeContext, kdf),
                SyntaxKind.InvocationExpression);
        });
    }

    private static void AnalyzeCreation(SyntaxNodeAnalysisContext context, INamedTypeSymbol kdf)
    {
        var creation = (ObjectCreationExpressionSyntax)context.Node;

        if (context.SemanticModel.GetTypeInfo(creation, context.CancellationToken).Type is not { } type
            || !SymbolEqualityComparer.Default.Equals(type, kdf)
            || creation.ArgumentList is null
            || context.SemanticModel.GetSymbolInfo(creation, context.CancellationToken).Symbol
                is not IMethodSymbol constructor)
        {
            return;
        }

        Check(context, constructor, creation.ArgumentList.Arguments, "the Rfc2898DeriveBytes constructor");
    }

    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context, INamedTypeSymbol kdf)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;

        if (context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol
                is not IMethodSymbol method
            || !method.IsStatic
            || !string.Equals(method.Name, "Pbkdf2", StringComparison.Ordinal)
            || !SymbolEqualityComparer.Default.Equals(method.ContainingType, kdf))
        {
            return;
        }

        Check(context, method, invocation.ArgumentList.Arguments, "Rfc2898DeriveBytes.Pbkdf2");
    }

    private static void Check(
        SyntaxNodeAnalysisContext context,
        IMethodSymbol method,
        SeparatedSyntaxList<ArgumentSyntax> arguments,
        string label)
    {
        for (var i = 0; i < arguments.Count && i < method.Parameters.Length; i++)
        {
            var parameter = method.Parameters[i];
            var argument = arguments[i];

            if (parameter.RefKind is not RefKind.None
                || !(string.Equals(parameter.Name, SaltParameterName, StringComparison.Ordinal)
                     || (parameter.Name.StartsWith("salt", StringComparison.OrdinalIgnoreCase)
                         && parameter.Type is IArrayTypeSymbol)))
            {
                continue;
            }

            if (IsFixedSalt(argument.Expression, context))
            {
                context.ReportDiagnostic(Diagnostic.Create(Rule, argument.GetLocation(), label));
            }

            return;
        }
    }

    private static bool IsFixedSalt(ExpressionSyntax expression, SyntaxNodeAnalysisContext context)
    {
        var value = UnwrapParentheses(expression);

        return IsConstantArray(value)
               || IsConstantDecoderCall(value, context)
               || IsInitializedFromFixedSalt(value, context);
    }

    private static bool IsConstantArray(ExpressionSyntax value)
    {
        return value is ArrayCreationExpressionSyntax { Initializer: not null }
            or ImplicitArrayCreationExpressionSyntax { Initializer: not null };
    }

    private static bool IsConstantDecoderCall(ExpressionSyntax value, SyntaxNodeAnalysisContext context)
    {
        if (value is not InvocationExpressionSyntax invocation
            || invocation.ArgumentList.Arguments.Count is not 1
            || context.SemanticModel.GetConstantValue(
                    invocation.ArgumentList.Arguments[0].Expression,
                    context.CancellationToken)
                is not { HasValue: true, Value: string })
        {
            return false;
        }

        return context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol
            is IMethodSymbol method
            && (IsEncodingGetBytes(method) || IsConstantDecoder(method));
    }

    private static bool IsInitializedFromFixedSalt(ExpressionSyntax value, SyntaxNodeAnalysisContext context)
    {
        if (value is not IdentifierNameSyntax identifier
            || context.SemanticModel.GetSymbolInfo(identifier, context.CancellationToken).Symbol
                is not (ILocalSymbol or IFieldSymbol))
        {
            return false;
        }

        var symbol = context.SemanticModel.GetSymbolInfo(identifier, context.CancellationToken).Symbol;
        if (symbol is null || symbol.DeclaringSyntaxReferences.Length is not 1)
        {
            return false;
        }

        return symbol.DeclaringSyntaxReferences[0].GetSyntax(context.CancellationToken)
            is VariableDeclaratorSyntax { Initializer.Value: { } initializer }
            && symbol.DeclaringSyntaxReferences[0].SyntaxTree == context.SemanticModel.SyntaxTree
            && IsFixedSalt(initializer, context);
    }

    private static bool IsEncodingGetBytes(IMethodSymbol method)
    {
        return string.Equals(method.Name, "GetBytes", StringComparison.Ordinal)
               && method.ContainingType.ToDisplayString().StartsWith("System.Text.", StringComparison.Ordinal);
    }

    private static bool IsConstantDecoder(IMethodSymbol method)
    {
        return string.Equals(method.ContainingType.ToDisplayString(), "System.Convert", StringComparison.Ordinal)
               && (string.Equals(method.Name, "FromHexString", StringComparison.Ordinal)
                   || string.Equals(method.Name, "FromBase64String", StringComparison.Ordinal));
    }

    private static ExpressionSyntax UnwrapParentheses(ExpressionSyntax expression)
    {
        var current = expression;
        while (current is ParenthesizedExpressionSyntax parenthesized)
        {
            current = parenthesized.Expression;
        }

        return current;
    }
}
