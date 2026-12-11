using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Style;

/// <summary>
///     E128363: Reports a method-like body that exceeds a line or statement limit, because a
///     long body hides its branches and its order of operations.
/// </summary>
/// <remarks>
///     <para>
///         The rule reads methods, local functions, constructors, destructors, operators,
///         conversion operators, properties, indexers, and events, including their accessors.
///         A body over the line limit or the statement limit reports on the member name. The
///         default limits are 60 lines and 40 statements. The rule reads
///         <c lang="csharp">e128_max_method_lines</c> and
///         <c lang="csharp">e128_max_method_statements</c>. A limit of 0 turns that dimension
///         off.
///     </para>
///     <para>
///         The line count is the difference between the end and start line of the body, so blank
///         lines and comments count. Local functions inside a body count toward it. An
///         expression body is read, but a single expression almost never reaches a limit. The
///         rule skips generated code and offers no code fix, because choosing the seam between
///         the extracted methods is a design decision.
///     </para>
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class MethodTooLongAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128363";

    internal const string LinesOptionKey = "e128_max_method_lines";

    internal const string StatementsOptionKey = "e128_max_method_statements";

    internal const int DefaultMaximumLines = 60;

    internal const int DefaultMaximumStatements = 40;

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Method is too long",
        "Method is too long ({0})",
        "E128-Style",
        DiagnosticSeverity.Warning,
        true,
        "A method body over the line or statement limit is harder to read, review and test. Extract a part of the body into a method that names what it does.");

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

        context.RegisterSyntaxNodeAction(
            Analyze,
            SyntaxKind.MethodDeclaration,
            SyntaxKind.LocalFunctionStatement,
            SyntaxKind.PropertyDeclaration,
            SyntaxKind.IndexerDeclaration,
            SyntaxKind.EventDeclaration,
            SyntaxKind.OperatorDeclaration,
            SyntaxKind.ConversionOperatorDeclaration,
            SyntaxKind.ConstructorDeclaration,
            SyntaxKind.DestructorDeclaration);
    }

    private static void Analyze(SyntaxNodeAnalysisContext context)
    {
        if (DescribeNode(context.Node) is not { } body)
        {
            return;
        }

        AnalyzeBody(context, body.Block, body.Token);
        AnalyzeBody(context, body.ExpressionBody, body.Token);
        AnalyzeAccessors(context, body.Accessors);
    }

    private static (BlockSyntax? Block, ArrowExpressionClauseSyntax? ExpressionBody, SyntaxToken Token, AccessorListSyntax? Accessors)? DescribeNode(
        SyntaxNode node)
    {
        return node switch
        {
            MethodDeclarationSyntax method => (method.Body, method.ExpressionBody, method.Identifier, null),
            LocalFunctionStatementSyntax local => (local.Body, local.ExpressionBody, local.Identifier, null),
            OperatorDeclarationSyntax @operator => (@operator.Body, @operator.ExpressionBody, @operator.OperatorToken, null),
            ConversionOperatorDeclarationSyntax conversion => (conversion.Body, conversion.ExpressionBody, conversion.ImplicitOrExplicitKeyword, null),
            ConstructorDeclarationSyntax constructor => (constructor.Body, constructor.ExpressionBody, constructor.Identifier, null),
            DestructorDeclarationSyntax destructor => (destructor.Body, destructor.ExpressionBody, destructor.Identifier, null),
            _ => DescribeMember(node),
        };
    }

    private static (BlockSyntax? Block, ArrowExpressionClauseSyntax? ExpressionBody, SyntaxToken Token, AccessorListSyntax? Accessors)? DescribeMember(
        SyntaxNode node)
    {
        return node switch
        {
            PropertyDeclarationSyntax property => (null, property.ExpressionBody, property.Identifier, property.AccessorList),
            IndexerDeclarationSyntax indexer => (null, indexer.ExpressionBody, indexer.ThisKeyword, indexer.AccessorList),
            EventDeclarationSyntax @event => (null, null, @event.Identifier, @event.AccessorList),
            _ => null,
        };
    }

    private static void AnalyzeAccessors(SyntaxNodeAnalysisContext context, AccessorListSyntax? accessorList)
    {
        if (accessorList is null)
        {
            return;
        }

        foreach (var accessor in accessorList.Accessors)
        {
            AnalyzeBody(context, accessor.Body, accessor.Keyword);
            AnalyzeBody(context, accessor.ExpressionBody, accessor.Keyword);
        }
    }

    private static void AnalyzeBody(SyntaxNodeAnalysisContext context, SyntaxNode? body, SyntaxToken reportToken)
    {
        if (body is null)
        {
            return;
        }

        var options = context.Options.AnalyzerConfigOptionsProvider.GetOptions(context.Node.SyntaxTree);
        var maximumLines = OptionReader.ReadInt(options, LinesOptionKey, DefaultMaximumLines, 0);
        var span = body.GetLocation().GetLineSpan();
        var lines = span.EndLinePosition.Line - span.StartLinePosition.Line;
        if (maximumLines > 0 && lines > maximumLines)
        {
            Report(context, reportToken, Describe(lines, "lines", maximumLines));
            return;
        }

        var maximumStatements = OptionReader.ReadInt(options, StatementsOptionKey, DefaultMaximumStatements, 0);
        if (maximumStatements <= 0)
        {
            return;
        }

        var statements = CountStatements(body);
        if (statements <= maximumStatements)
        {
            return;
        }

        Report(context, reportToken, Describe(statements, "statements", maximumStatements));
    }

    private static void Report(SyntaxNodeAnalysisContext context, SyntaxToken token, string detail)
    {
        context.ReportDiagnostic(Diagnostic.Create(Rule, token.GetLocation(), detail));
    }

    private static string Describe(int count, string noun, int maximum)
    {
        return count.ToString(CultureInfo.InvariantCulture)
            + " " + noun
            + ", maximum allowed: "
            + maximum.ToString(CultureInfo.InvariantCulture);
    }

    private static int CountStatements(SyntaxNode body)
    {
        return body.DescendantNodesAndSelf()
            .OfType<StatementSyntax>()
            .Count(static statement => statement is not (BlockSyntax or LocalFunctionStatementSyntax));
    }
}
