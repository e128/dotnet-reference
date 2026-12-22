using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Security;

/// <summary>
///     E128266: A certificate chain build discards its result, or its policy drops a
///     verification check. Either form accepts a certificate the chain would reject.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CertificateChainBypassAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128266";

    private const string ChainMetadataName = "System.Security.Cryptography.X509Certificates.X509Chain";

    private const string PolicyMetadataName = "System.Security.Cryptography.X509Certificates.X509ChainPolicy";

    private const string FlagsMetadataName = "System.Security.Cryptography.X509Certificates.X509VerificationFlags";

    private const string RevocationMetadataName = "System.Security.Cryptography.X509Certificates.X509RevocationMode";

    private const string BuildName = "Build";

    private const string VerificationFlagsName = "VerificationFlags";

    private const string RevocationModeName = "RevocationMode";

    private const string NoCheckName = "NoCheck";

    private const string ChainStatusName = "ChainStatus";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Certificate chain build result is ignored or its policy is weakened",
        "{0}: check the chain result and keep every verification check enabled",
        "E128-Security",
        DiagnosticSeverity.Warning,
        true,
        "A certificate chain that discards its Build result, or whose policy ignores a check, accepts a certificate the chain would reject. Check the result and keep every verification check enabled.");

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
            if (!SyntaxTokenScan.ContainsAny(
                    start.Compilation,
                    ["X509Chain", "X509ChainPolicy", "X509VerificationFlags", "X509RevocationMode"],
                    start.CancellationToken))
            {
                return;
            }

            var chain = start.Compilation.GetTypeByMetadataName(ChainMetadataName);

            if (chain is null)
            {
                return;
            }

            var policy = start.Compilation.GetTypeByMetadataName(PolicyMetadataName);
            var flags = start.Compilation.GetTypeByMetadataName(FlagsMetadataName);
            var revocation = start.Compilation.GetTypeByMetadataName(RevocationMetadataName);

            start.RegisterSyntaxNodeAction(
                node => AnalyzeInvocation(node, chain),
                SyntaxKind.InvocationExpression);

            start.RegisterSyntaxNodeAction(
                node => AnalyzeAssignment(node, policy, flags, revocation),
                SyntaxKind.SimpleAssignmentExpression,
                SyntaxKind.OrAssignmentExpression);
        });
    }

    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context, INamedTypeSymbol chain)
    {
        if (context.Node is not InvocationExpressionSyntax invocation
            || !IsResultDiscarded(invocation, context)
            || context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol method
            || !string.Equals(method.Name, BuildName, StringComparison.Ordinal)
            || !SymbolEqualityComparer.Default.Equals(method.ContainingType, chain)
            || ReadsChainStatusLater(invocation, context))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            invocation.GetLocation(),
            "The certificate chain Build result is discarded"));
    }

    private static bool IsResultDiscarded(InvocationExpressionSyntax invocation, SyntaxNodeAnalysisContext context)
    {
        return invocation.Parent switch
        {
            ExpressionStatementSyntax => true,
            ConditionalAccessExpressionSyntax conditional => conditional.Parent is ExpressionStatementSyntax,
            AssignmentExpressionSyntax assignment => assignment.Parent is ExpressionStatementSyntax
                                                     && ReferenceEquals(assignment.Right, invocation)
                                                     && context.SemanticModel.GetSymbolInfo(assignment.Left, context.CancellationToken).Symbol is IDiscardSymbol,
            _ => false,
        };
    }

    private static bool ReadsChainStatusLater(InvocationExpressionSyntax invocation, SyntaxNodeAnalysisContext context)
    {
        if (ChainReceiver(invocation) is not { } receiver
            || context.SemanticModel.GetSymbolInfo(receiver, context.CancellationToken).Symbol is not { } chainSymbol
            || invocation.FirstAncestorOrSelf<MemberDeclarationSyntax>() is not { } member)
        {
            return false;
        }

        return member.DescendantNodes()
            .OfType<MemberAccessExpressionSyntax>()
            .Any(access => IsChainStatusRead(access, invocation, chainSymbol, context)
                           && GatesOutcome(access));
    }

    private static bool GatesOutcome(SyntaxNode read)
    {
        for (var current = read; current.Parent is { } parent; current = parent)
        {
            if (ClassifyGate(parent, current) is { } gates)
            {
                return gates;
            }
        }

        return false;
    }

    private static bool? ClassifyGate(SyntaxNode parent, SyntaxNode child)
    {
        if (parent is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax or MemberDeclarationSyntax)
        {
            return false;
        }

        return parent is ReturnStatementSyntax or ThrowStatementSyntax or ThrowExpressionSyntax
            ? true
            : ClassifyCondition(parent, child);
    }

    private static bool? ClassifyCondition(SyntaxNode parent, SyntaxNode child)
    {
        return parent switch
        {
            IfStatementSyntax ifStatement when ifStatement.Condition == child => DecidesOutcome(ifStatement),
            WhileStatementSyntax whileStatement when whileStatement.Condition == child => DecidesOutcome(whileStatement),
            ForEachStatementSyntax forEach when forEach.Expression == child => DecidesOutcome(forEach.Statement),
            _ => null,
        };
    }

    private static bool DecidesOutcome(SyntaxNode statement)
    {
        return statement
            .DescendantNodesAndSelf(static node => node is not AnonymousFunctionExpressionSyntax and not LocalFunctionStatementSyntax)
            .Any(static node => node is ReturnStatementSyntax or ThrowStatementSyntax or ThrowExpressionSyntax);
    }

    private static ExpressionSyntax? ChainReceiver(InvocationExpressionSyntax invocation)
    {
        return invocation.Expression switch
        {
            MemberAccessExpressionSyntax access => access.Expression,
            MemberBindingExpressionSyntax => (invocation.Parent as ConditionalAccessExpressionSyntax)?.Expression,
            _ => null,
        };
    }

    private static bool IsChainStatusRead(
        MemberAccessExpressionSyntax access,
        InvocationExpressionSyntax invocation,
        ISymbol chainSymbol,
        SyntaxNodeAnalysisContext context)
    {
        return access.SpanStart >= invocation.Span.End
               && string.Equals(access.Name.Identifier.ValueText, ChainStatusName, StringComparison.Ordinal)
               && SymbolEqualityComparer.Default.Equals(
                   context.SemanticModel.GetSymbolInfo(access.Expression, context.CancellationToken).Symbol,
                   chainSymbol);
    }

    private static void AnalyzeAssignment(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol? policy,
        INamedTypeSymbol? flags,
        INamedTypeSymbol? revocation)
    {
        if (context.Node is not AssignmentExpressionSyntax assignment
            || context.SemanticModel.GetSymbolInfo(assignment.Left, context.CancellationToken).Symbol is not IPropertySymbol property
            || policy is null
            || !SymbolEqualityComparer.Default.Equals(property.ContainingType, policy))
        {
            return;
        }

        var message = BypassMessage(assignment, property, context, flags, revocation);

        if (message is null)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, assignment.GetLocation(), message));
    }

    private static string? BypassMessage(
        AssignmentExpressionSyntax assignment,
        IPropertySymbol property,
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol? flags,
        INamedTypeSymbol? revocation)
    {
        return property.Name switch
        {
            VerificationFlagsName => WeakenedFlags(assignment.Right, context, flags) is { } weakened
                ? $"The chain policy ignores the '{weakened}' check"
                : null,
            RevocationModeName when assignment.IsKind(SyntaxKind.SimpleAssignmentExpression) => IsNoCheck(assignment.Right, context, revocation)
                ? "The chain policy disables revocation checking"
                : null,
            _ => null,
        };
    }

    private static string? WeakenedFlags(
        ExpressionSyntax expression,
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol? flags)
    {
        if (flags is null)
        {
            return null;
        }

        var constant = context.SemanticModel.GetConstantValue(expression, context.CancellationToken);

        if (!constant.HasValue || constant.Value is not int value || value is 0)
        {
            return null;
        }

        foreach (var field in flags.GetMembers().OfType<IFieldSymbol>())
        {
            if (field.HasConstantValue && field.ConstantValue is int flag && flag is not 0 && (value & flag) is not 0)
            {
                return field.Name;
            }
        }

        return VerificationFlagsName;
    }

    private static bool IsNoCheck(
        ExpressionSyntax expression,
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol? revocation)
    {
        if (revocation is null || FlagValue(revocation, NoCheckName) is not { } noCheck)
        {
            return false;
        }

        var constant = context.SemanticModel.GetConstantValue(expression, context.CancellationToken);

        return constant.HasValue && constant.Value is int value && value == noCheck;
    }

    private static int? FlagValue(INamedTypeSymbol type, string name)
    {
        foreach (var member in type.GetMembers(name).OfType<IFieldSymbol>())
        {
            if (member.HasConstantValue && member.ConstantValue is int value)
            {
                return value;
            }
        }

        return null;
    }
}
