using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using E128.Analyzers.Testing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Security;

/// <summary>
///     E128285: Flags a password written in source and passed to <c lang="csharp">NetworkCredential</c>
///     or to an Identity <c lang="csharp">UserManager</c> password method. A known password on a
///     seeded account is an open door. Ported from DotnetSecurityAnalyzers DSA007.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class HardcodedPasswordArgumentAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128285";

    private const string NetworkCredentialTypeName = "System.Net.NetworkCredential";

    private const string UserManagerTypeName = "Microsoft.AspNetCore.Identity.UserManager`1";

    private const string PasswordWord = "password";

    private const string HashWord = "hash";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Password is hardcoded",
        "The password is a hardcoded constant. Read it from a secret store.",
        "E128-Security",
        DiagnosticSeverity.Warning,
        true,
        "A seeded account with a known password is an open door in production. Ported from DotnetSecurityAnalyzers DSA007.");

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

        var networkCredential = context.Compilation.GetTypeByMetadataName(NetworkCredentialTypeName);
        var userManager = context.Compilation.GetTypeByMetadataName(UserManagerTypeName);

        if (networkCredential is null && userManager is null)
        {
            return;
        }

        if (networkCredential is not null)
        {
            context.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeCreation(nodeContext, networkCredential),
                SyntaxKind.ObjectCreationExpression);
        }

        if (userManager is not null)
        {
            context.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeInvocation(nodeContext, userManager),
                SyntaxKind.InvocationExpression);
        }
    }

    private static void AnalyzeCreation(SyntaxNodeAnalysisContext context, INamedTypeSymbol networkCredential)
    {
        var creation = (ObjectCreationExpressionSyntax)context.Node;
        if (context.SemanticModel.GetSymbolInfo(creation, context.CancellationToken).Symbol
                is not IMethodSymbol constructor
            || !SymbolEqualityComparer.Default.Equals(constructor.ContainingType, networkCredential))
        {
            return;
        }

        ReportPasswordArguments(context, creation.ArgumentList);
    }

    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context, INamedTypeSymbol userManager)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol
                is not IMethodSymbol method
            || !SymbolEqualityComparer.Default.Equals(method.ContainingType.OriginalDefinition, userManager))
        {
            return;
        }

        ReportPasswordArguments(context, invocation.ArgumentList);
    }

    private static void ReportPasswordArguments(
        SyntaxNodeAnalysisContext context,
        ArgumentListSyntax? argumentList)
    {
        if (argumentList is null)
        {
            return;
        }

        foreach (var argument in argumentList.Arguments)
        {
            if (argument.NameColon is not null
                || context.SemanticModel.GetOperation(argument, context.CancellationToken)
                    is not Microsoft.CodeAnalysis.Operations.IArgumentOperation operation
                || operation.Parameter is not { } parameter
                || !IsPasswordParameter(parameter.Name)
                || DevelopmentGuard.IsInside(argument))
            {
                continue;
            }

            var value = ConstantStringValue.TryResolve(
                argument.Expression,
                context.SemanticModel,
                new HashSet<ISymbol>(SymbolEqualityComparer.Default),
                context.CancellationToken);

            if (value is not null && !IsPlaceholder(value))
            {
                context.ReportDiagnostic(Diagnostic.Create(Rule, argument.Expression.GetLocation()));
            }
        }
    }

    private static bool IsPasswordParameter(string name)
    {
        return name.Contains(PasswordWord, StringComparison.OrdinalIgnoreCase)
               && !name.Contains(HashWord, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsPlaceholder(string value)
    {
        return value.Length is 0
               || (value.StartsWith("{", StringComparison.Ordinal) && value.EndsWith("}", StringComparison.Ordinal))
               || (value.StartsWith("<", StringComparison.Ordinal) && value.EndsWith(">", StringComparison.Ordinal))
               || value.StartsWith("${", StringComparison.Ordinal);
    }
}
