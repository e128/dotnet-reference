using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using E128.Analyzers.Testing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Security;

/// <summary>
///     E128282: Flags a <c lang="csharp">SymmetricSecurityKey</c> created from a value written in source.
///     The key signs every token, so a copy in the assembly lets a holder forge any identity.
///     Ported from DotnetSecurityAnalyzers DSA003.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class HardcodedJwtSigningKeyAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128282";

    private const string SymmetricSecurityKeyTypeName = "Microsoft.IdentityModel.Tokens.SymmetricSecurityKey";

    private const string ConvertTypeName = "System.Convert";

    private const string EncodingTypeName = "System.Text.Encoding";

    private const string FromBase64MethodName = "FromBase64String";

    private const string GetBytesMethodName = "GetBytes";

    private const string ToArrayMethodName = "ToArray";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "JWT signing key is hardcoded",
        "The JWT signing key is a hardcoded constant. Read it from a secret store.",
        "E128-Security",
        DiagnosticSeverity.Warning,
        true,
        "A signing key in source reaches every clone and the compiled assembly. A holder can forge a token for any user or role. Ported from DotnetSecurityAnalyzers DSA003.");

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
        if (XunitTestHelper.IsTestCompilation(context.Compilation, context.CancellationToken))
        {
            return;
        }

        var keyType = context.Compilation.GetTypeByMetadataName(SymmetricSecurityKeyTypeName);
        var encoding = context.Compilation.GetTypeByMetadataName(EncodingTypeName);
        var convert = context.Compilation.GetTypeByMetadataName(ConvertTypeName);

        if (keyType is null)
        {
            return;
        }

        context.RegisterSyntaxNodeAction(
            nodeContext => AnalyzeCreation(nodeContext, keyType, encoding, convert),
            SyntaxKind.ObjectCreationExpression,
            SyntaxKind.ImplicitObjectCreationExpression);
    }

    private static void AnalyzeCreation(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol keyType,
        INamedTypeSymbol? encoding,
        INamedTypeSymbol? convert)
    {
        if (context.Node is not ExpressionSyntax creation
            || creation is not (ObjectCreationExpressionSyntax or ImplicitObjectCreationExpressionSyntax)
            || context.SemanticModel.GetTypeInfo(creation, context.CancellationToken).Type is not { } createdType
            || !SymbolEqualityComparer.Default.Equals(createdType, keyType)
            || FirstArgument(creation) is not { } argument)
        {
            return;
        }

        if (!IsHardcodedKey(argument, context.SemanticModel, encoding, convert, context.CancellationToken))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, creation.GetLocation()));
    }

    private static ExpressionSyntax? FirstArgument(ExpressionSyntax creation)
    {
        var argumentList = creation switch
        {
            ObjectCreationExpressionSyntax explicitCreation => explicitCreation.ArgumentList,
            ImplicitObjectCreationExpressionSyntax implicitCreation => implicitCreation.ArgumentList,
            _ => null
        };

        return argumentList?.Arguments.Count is 1 ? argumentList.Arguments[0].Expression : null;
    }

    private static bool IsHardcodedKey(
        ExpressionSyntax expression,
        SemanticModel model,
        INamedTypeSymbol? encoding,
        INamedTypeSymbol? convert,
        CancellationToken cancellationToken)
    {
        return IsHardcodedKey(
            expression,
            model,
            encoding,
            convert,
            new HashSet<ISymbol>(SymbolEqualityComparer.Default),
            cancellationToken);
    }

    private static bool IsHardcodedKey(
        ExpressionSyntax expression,
        SemanticModel model,
        INamedTypeSymbol? encoding,
        INamedTypeSymbol? convert,
        HashSet<ISymbol> visited,
        CancellationToken cancellationToken)
    {
        var current = Unwrap(expression);

        if (current is ArrayCreationExpressionSyntax or ImplicitArrayCreationExpressionSyntax)
        {
            return IsConstantByteArray(current, model, cancellationToken);
        }

        if (current is InvocationExpressionSyntax invocation)
        {
            return IsHardcodedFromInvocation(invocation, model, encoding, convert, cancellationToken);
        }

        if (TryFollowInitializer(current, model, visited, cancellationToken) is { } initializer)
        {
            return IsHardcodedKey(initializer, model, encoding, convert, visited, cancellationToken);
        }

        return ConstantStringValue.IsHardcodedString(current, model, cancellationToken);
    }

    private static ExpressionSyntax? TryFollowInitializer(
        ExpressionSyntax current,
        SemanticModel model,
        HashSet<ISymbol> visited,
        CancellationToken cancellationToken)
    {
        if (current is not IdentifierNameSyntax and not MemberAccessExpressionSyntax
            || model.GetSymbolInfo(current, cancellationToken).Symbol is not { } symbol
            || symbol is not (ILocalSymbol or IFieldSymbol))
        {
            return null;
        }

        return CanFollow(symbol, current.SyntaxTree, model, visited, cancellationToken)
            ? ConstantStringValue.Initializer(symbol, cancellationToken)
            : null;
    }

    private static bool CanFollow(
        ISymbol symbol,
        SyntaxTree syntaxTree,
        SemanticModel model,
        HashSet<ISymbol> visited,
        CancellationToken cancellationToken)
    {
        return visited.Add(symbol)
               && (symbol is not IFieldSymbol field || CanFollowField(field, syntaxTree))
               && !ConstantStringValue.HasReassignment(symbol, model, cancellationToken);
    }

    private static bool CanFollowField(IFieldSymbol field, SyntaxTree syntaxTree)
    {
        return (field.IsConst || field.IsReadOnly)
               && field.DeclaringSyntaxReferences.Any(reference => reference.SyntaxTree == syntaxTree);
    }

    private static bool IsHardcodedFromInvocation(
        InvocationExpressionSyntax invocation,
        SemanticModel model,
        INamedTypeSymbol? encoding,
        INamedTypeSymbol? convert,
        CancellationToken cancellationToken)
    {
        if (invocation.Expression is not MemberAccessExpressionSyntax member
            || model.GetSymbolInfo(invocation, cancellationToken).Symbol is not IMethodSymbol method)
        {
            return false;
        }

        if (IsUtf8Array(method, member))
        {
            return true;
        }

        if (invocation.ArgumentList.Arguments.Count is not 1)
        {
            return false;
        }

        var argument = invocation.ArgumentList.Arguments[0].Expression;

        return IsFromConvert(method, convert, argument, model, cancellationToken)
               || IsFromEncoding(method, encoding, argument, model, cancellationToken);
    }

    private static bool IsFromConvert(
        IMethodSymbol method,
        INamedTypeSymbol? convert,
        ExpressionSyntax argument,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        return string.Equals(method.Name, FromBase64MethodName, StringComparison.Ordinal)
               && SymbolEqualityComparer.Default.Equals(method.ContainingType, convert)
               && ConstantStringValue.IsHardcodedString(argument, model, cancellationToken);
    }

    private static bool IsFromEncoding(
        IMethodSymbol method,
        INamedTypeSymbol? encoding,
        ExpressionSyntax argument,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        return string.Equals(method.Name, GetBytesMethodName, StringComparison.Ordinal)
               && SymbolEqualityComparer.Default.Equals(method.ContainingType, encoding)
               && ConstantStringValue.IsHardcodedString(argument, model, cancellationToken);
    }

    private static bool IsUtf8Array(IMethodSymbol method, MemberAccessExpressionSyntax member)
    {
        return string.Equals(method.Name, ToArrayMethodName, StringComparison.Ordinal)
               && Unwrap(member.Expression) is LiteralExpressionSyntax literal
               && literal.IsKind(SyntaxKind.Utf8StringLiteralExpression);
    }

    private static bool IsConstantByteArray(
        ExpressionSyntax creation,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        var initializer = creation switch
        {
            ArrayCreationExpressionSyntax explicitCreation => explicitCreation.Initializer,
            ImplicitArrayCreationExpressionSyntax implicitCreation => implicitCreation.Initializer,
            _ => null
        };

        if (initializer is null || initializer.Expressions.Count is 0)
        {
            return false;
        }

        foreach (var expression in initializer.Expressions)
        {
            if (!model.GetConstantValue(expression, cancellationToken).HasValue)
            {
                return false;
            }
        }

        return true;
    }

    private static ExpressionSyntax Unwrap(ExpressionSyntax expression)
    {
        var current = expression;

        while (true)
        {
            switch (current)
            {
                case ParenthesizedExpressionSyntax parenthesized:
                    current = parenthesized.Expression;
                    break;
                case CastExpressionSyntax cast:
                    current = cast.Expression;
                    break;
                default:
                    return current;
            }
        }
    }
}
