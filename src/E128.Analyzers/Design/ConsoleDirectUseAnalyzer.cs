using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Design;

/// <summary>
///     E128045: Flags direct usage of <c lang="csharp">System.Console</c> members.
///     Use <c lang="csharp">ILogger</c> (services) or <c lang="csharp">ITerminalWriter</c>/<c lang="csharp">ITerminalPrompt</c> (CLI) instead.
/// </summary>
/// <remarks>
///     No code fix is provided — the replacement depends on whether the consuming code
///     is a service (use <c lang="csharp">ILogger</c>) or a CLI tool (use <c lang="csharp">ITerminalPrompt</c>).
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ConsoleDirectUseAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128045";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Avoid direct System.Console usage",
        "Use ILogger (services) or ITerminalWriter/ITerminalPrompt (CLI) instead of System.Console.{0}",
        "E128-Design",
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
        context.RegisterCompilationStartAction(static start =>
        {
            if (!SyntaxTokenScan.ContainsAny(start.Compilation, ["Console"], start.CancellationToken))
            {
                return;
            }

            start.RegisterSyntaxNodeAction(AnalyzeNode, SyntaxKind.SimpleMemberAccessExpression);
        });
    }

    private static void AnalyzeNode(SyntaxNodeAnalysisContext context)
    {
        var memberAccess = (MemberAccessExpressionSyntax)context.Node;
        var symbolInfo = context.SemanticModel.GetSymbolInfo(memberAccess, context.CancellationToken);
        var symbol = symbolInfo.Symbol;
        if (symbol is null)
        {
            return;
        }

        var containingType = symbol.ContainingType;
        if (containingType is null)
        {
            return;
        }

        if (!IsSystemConsole(containingType) || IsExempt(context))
        {
            return;
        }

        var memberName = memberAccess.Name.Identifier.ValueText;
        context.ReportDiagnostic(Diagnostic.Create(Rule, memberAccess.GetLocation(), memberName));
    }

    private static bool IsSystemConsole(INamedTypeSymbol type)
    {
        return string.Equals(type.Name, "Console", StringComparison.Ordinal)
               && Namespaces.Equals(type.ContainingNamespace, "System");
    }

    private static bool IsExempt(SyntaxNodeAnalysisContext context)
    {
        if (context.Node.Ancestors().OfType<GlobalStatementSyntax>().Any())
        {
            return true;
        }

        if (context.ContainingSymbol?.ContainingType is not { } containingType)
        {
            return false;
        }

        return string.Equals(containingType.Name, "Program", StringComparison.Ordinal)
               || ImplementsTerminalAbstraction(containingType);
    }

    private static bool ImplementsTerminalAbstraction(INamedTypeSymbol type)
    {
        foreach (var @interface in type.AllInterfaces)
        {
            if (string.Equals(@interface.Name, "ITerminalWriter", StringComparison.Ordinal)
                || string.Equals(@interface.Name, "ITerminalPrompt", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
