using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     Reports <c lang="csharp">Process.Start()</c> when the same member redirects standard output or standard
///     error and never reads the redirected stream. The child blocks once the pipe buffer fills.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class RedirectedStreamNeverReadAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128366";

    private const string RedirectStandardOutput = "RedirectStandardOutput";

    private const string RedirectStandardError = "RedirectStandardError";

    private const string UseShellExecute = "UseShellExecute";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Redirected process stream is never read",
        "Process '{0}' redirects a standard stream that nothing reads, so the child can block when the pipe fills",
        "E128-Reliability",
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
        context.RegisterSyntaxNodeAction(Analyze, SyntaxKind.InvocationExpression);
    }

    private static void Analyze(SyntaxNodeAnalysisContext context)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;

        if (invocation.ArgumentList.Arguments.Count is not 0
            || invocation.Expression is not MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Start" } access)
        {
            return;
        }

        if (context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol { IsStatic: false } method
            || !TypeSymbols.IsNamed(method.ContainingType, "Process", "System.Diagnostics"))
        {
            return;
        }

        var scan = Scan(context, GetScope(invocation, context.CancellationToken));
        var missingRead = (scan.RedirectsOutput && !scan.ReadsOutput)
                          || (scan.RedirectsError && !scan.ReadsError);
        if (scan.ShellExecute || !missingRead)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.GetLocation(), access.Expression.ToString()));
    }

    private static ScanResult Scan(SyntaxNodeAnalysisContext context, SyntaxNode scope)
    {
        var result = new ScanResult();
        foreach (var node in scope.DescendantNodes(static _ => true))
        {
            if (node is AssignmentExpressionSyntax assignment)
            {
                ApplyAssignment(context, assignment, result);
            }
            else if (node is MemberAccessExpressionSyntax read)
            {
                ApplyRead(context, read, result);
            }
        }

        return result;
    }

    private static void ApplyAssignment(
        SyntaxNodeAnalysisContext context,
        AssignmentExpressionSyntax assignment,
        ScanResult result)
    {
        if (!assignment.IsKind(SyntaxKind.SimpleAssignmentExpression)
            || GetFlagName(assignment.Left) is not { } name
            || !IsStartInfoProperty(context, assignment.Left)
            || context.SemanticModel.GetConstantValue(assignment.Right, context.CancellationToken) is not { HasValue: true, Value: true })
        {
            return;
        }

        if (string.Equals(name, UseShellExecute, StringComparison.Ordinal))
        {
            result.ShellExecute = true;
            return;
        }

        if (string.Equals(name, RedirectStandardOutput, StringComparison.Ordinal))
        {
            result.RedirectsOutput = true;
            return;
        }

        result.RedirectsError = true;
    }

    private static void ApplyRead(
        SyntaxNodeAnalysisContext context,
        MemberAccessExpressionSyntax read,
        ScanResult result)
    {
        if (!IsProcessMember(context, read))
        {
            return;
        }

        var name = read.Name.Identifier.ValueText;
        if (string.Equals(name, "StandardOutput", StringComparison.Ordinal)
            || string.Equals(name, "BeginOutputReadLine", StringComparison.Ordinal))
        {
            result.ReadsOutput = true;
        }
        else if (string.Equals(name, "StandardError", StringComparison.Ordinal)
                 || string.Equals(name, "BeginErrorReadLine", StringComparison.Ordinal))
        {
            result.ReadsError = true;
        }
    }

    private static SyntaxNode GetScope(SyntaxNode node, System.Threading.CancellationToken cancellationToken)
    {
        var member = node.FirstAncestorOrSelf<MemberDeclarationSyntax>();
        return member is null or GlobalStatementSyntax ? node.SyntaxTree.GetRoot(cancellationToken) : member;
    }

    private static string? GetFlagName(ExpressionSyntax left)
    {
        var name = left switch
        {
            MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText,
            IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
            _ => null,
        };

        return string.Equals(name, RedirectStandardOutput, StringComparison.Ordinal)
               || string.Equals(name, RedirectStandardError, StringComparison.Ordinal)
               || string.Equals(name, UseShellExecute, StringComparison.Ordinal)
            ? name
            : null;
    }

    private static bool IsStartInfoProperty(SyntaxNodeAnalysisContext context, ExpressionSyntax left)
    {
        return context.SemanticModel.GetSymbolInfo(left, context.CancellationToken).Symbol is IPropertySymbol property
               && TypeSymbols.IsNamed(property.ContainingType, "ProcessStartInfo", "System.Diagnostics");
    }

    private static bool IsProcessMember(SyntaxNodeAnalysisContext context, MemberAccessExpressionSyntax access)
    {
        return context.SemanticModel.GetSymbolInfo(access, context.CancellationToken).Symbol is { } symbol
               && TypeSymbols.IsNamed(symbol.ContainingType, "Process", "System.Diagnostics");
    }

    private sealed class ScanResult
    {
        internal bool RedirectsOutput { get; set; }

        internal bool RedirectsError { get; set; }

        internal bool ReadsOutput { get; set; }

        internal bool ReadsError { get; set; }

        internal bool ShellExecute { get; set; }
    }
}
