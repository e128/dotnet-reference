using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Performance;

/// <summary>
///     E128473: Reports an explicit status code of 200 passed to the UTF-8
///     <c lang="csharp">Results.Text</c> or <c lang="csharp">TypedResults.Text</c> overload that takes a
///     <c lang="csharp">ReadOnlySpan&lt;byte&gt;</c>. That result resolves the logger factory and creates
///     a logger on every execution when a status code is set. The response already defaults to 200.
/// </summary>
/// <remarks>
///     The string overload creates its logger whether or not a status code is set, so the rule skips
///     it. The rule also skips a call whose enclosing body assigns <c lang="csharp">HttpResponse.StatusCode</c>,
///     because there the explicit 200 resets an earlier status.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class Utf8TextResultStatusCodeAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128473";

    private const string TextName = "Text";

    private const string StatusCodeName = "statusCode";

    private const int DefaultStatusCode = 200;

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "UTF-8 text result sets the default status code",
        "{0} with status code 200 creates a logger on every execution; check whether the result must set the status code",
        "E128-Performance",
        DiagnosticSeverity.Info,
        true,
        "The UTF-8 text result resolves ILoggerFactory and creates a logger only when a status code is set. " +
        "Omit the status code only when the result does not need to replace a status set earlier in the request.");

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
            if (!SyntaxTokenScan.ContainsAny(start.Compilation, [TextName], start.CancellationToken))
            {
                return;
            }

            var types = new Types(start.Compilation);
            if (!types.HasSurface)
            {
                return;
            }

            start.RegisterOperationAction(
                operationContext => AnalyzeInvocation(operationContext, types),
                OperationKind.Invocation);
        });
    }

    private static void AnalyzeInvocation(OperationAnalysisContext context, Types types)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod;
        if (!string.Equals(method.Name, TextName, StringComparison.Ordinal)
            || !(MetadataTypes.Contains(types.Results, method.ContainingType)
                 || MetadataTypes.Contains(types.TypedResults, method.ContainingType))
            || !IsByteSpan(method.Parameters.FirstOrDefault()?.Type)
            || ArgumentLookup.Named(invocation.Arguments, StatusCodeName) is not { ArgumentKind: ArgumentKind.Explicit } argument
            || OperationUnwrapper.Conversions(argument.Value).ConstantValue is not { HasValue: true, Value: DefaultStatusCode }
            || WritesStatusCode(invocation.Syntax, invocation.SemanticModel, types, context))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            argument.Value.Syntax.GetLocation(),
            $"{method.ContainingType.Name}.{method.Name}"));
    }

    private static bool IsByteSpan(ITypeSymbol? type)
    {
        return type is INamedTypeSymbol { TypeArguments.Length: 1 } span
               && span.TypeArguments[0].SpecialType is SpecialType.System_Byte
               && TypeSymbols.IsNamed(span, "ReadOnlySpan", "System");
    }

    private static bool WritesStatusCode(
        SyntaxNode call,
        SemanticModel? model,
        Types types,
        OperationAnalysisContext context)
    {
        if (model is null)
        {
            return false;
        }

        var scope = call.Ancestors().First(IsBodyBoundary);

        foreach (var assignment in scope.DescendantNodes().OfType<AssignmentExpressionSyntax>())
        {
            if (assignment.Left is MemberAccessExpressionSyntax target
                && string.Equals(target.Name.Identifier.ValueText, "StatusCode", StringComparison.Ordinal)
                && model.GetSymbolInfo(target, context.CancellationToken).Symbol is IPropertySymbol property
                && MetadataTypes.Contains(types.HttpResponse, property.ContainingType))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsBodyBoundary(SyntaxNode node)
    {
        return node is AnonymousFunctionExpressionSyntax
            or LocalFunctionStatementSyntax
            or BaseMethodDeclarationSyntax
            or AccessorDeclarationSyntax
            or CompilationUnitSyntax;
    }

    private sealed class Types
    {
        internal Types(Compilation compilation)
        {
            Results = MetadataTypes.Find(compilation, "Microsoft.AspNetCore.Http.Results");
            TypedResults = MetadataTypes.Find(compilation, "Microsoft.AspNetCore.Http.TypedResults");
            HttpResponse = MetadataTypes.Find(compilation, "Microsoft.AspNetCore.Http.HttpResponse");
        }

        internal ImmutableArray<INamedTypeSymbol> Results { get; }

        internal ImmutableArray<INamedTypeSymbol> TypedResults { get; }

        internal ImmutableArray<INamedTypeSymbol> HttpResponse { get; }

        internal bool HasSurface => !Results.IsEmpty || !TypedResults.IsEmpty;
    }
}
