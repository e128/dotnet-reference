using System;
using System.Collections.Immutable;
using System.Linq;
using E128.Analyzers.Testing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128291: Flags a reference-type access in a finalizer, or in the non-disposing path of
///     <c lang="csharp">Dispose(bool)</c>. The finalizer runs in an order the runtime does not
///     guarantee. Ported from IDisposableAnalyzers IDISP023.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ReferenceTypeInFinalizerAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128291";

    private static readonly string[] InteropTypeNames =
    [
        "System.Runtime.InteropServices.Marshal",
        "System.Runtime.InteropServices.NativeMemory"
    ];

    private static readonly string[] PinvokeAttributeNames =
    [
        "System.Runtime.InteropServices.DllImportAttribute",
        "System.Runtime.InteropServices.LibraryImportAttribute"
    ];

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Reference type used in finalizer context",
        "A reference type is used in finalizer context. Move the access inside the disposing branch.",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "The finalizer runs in an order the runtime does not guarantee. A reference-type access can observe a torn object or a collected dependency. Ported from IDisposableAnalyzers IDISP023.");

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
            if (XunitTestHelper.IsTestCompilation(start.Compilation, start.CancellationToken))
            {
                return;
            }

            start.RegisterSyntaxNodeAction(AnalyzeDestructor, SyntaxKind.DestructorDeclaration);
            start.RegisterSyntaxNodeAction(AnalyzeMethod, SyntaxKind.MethodDeclaration);
        });
    }

    private static void AnalyzeDestructor(SyntaxNodeAnalysisContext context)
    {
        var destructor = (DestructorDeclarationSyntax)context.Node;

        if (destructor.Body is not { } body)
        {
            return;
        }

        new FinalizerWalker(context, safeSpan: null).Visit(body);
    }

    private static void AnalyzeMethod(SyntaxNodeAnalysisContext context)
    {
        var method = (MethodDeclarationSyntax)context.Node;

        if (method.Body is null
            || !string.Equals(method.Identifier.ValueText, "Dispose", StringComparison.Ordinal)
            || context.SemanticModel.GetDeclaredSymbol(method, context.CancellationToken)
            is not IMethodSymbol symbol
            || symbol.Parameters.Length is not 1
            || symbol.Parameters[0].Type.SpecialType is not SpecialType.System_Boolean)
        {
            return;
        }

        var safeSpan = SafeSpan(method.Body, symbol.Parameters[0], context);
        new FinalizerWalker(context, safeSpan).Visit(method.Body);
    }

    private static TextSpan? SafeSpan(
        BlockSyntax body,
        IParameterSymbol disposing,
        SyntaxNodeAnalysisContext context)
    {
        foreach (var ifStatement in body.DescendantNodes().OfType<IfStatementSyntax>())
        {
            if (ifStatement.Condition is IdentifierNameSyntax identifier
                && SymbolEqualityComparer.Default.Equals(
                    context.SemanticModel.GetSymbolInfo(identifier, context.CancellationToken).Symbol,
                    disposing))
            {
                return ifStatement.Statement.Span;
            }
        }

        return null;
    }

    private sealed class FinalizerWalker : CSharpSyntaxWalker
    {
        private readonly SyntaxNodeAnalysisContext _context;

        private readonly TextSpan? _safeSpan;

        internal FinalizerWalker(SyntaxNodeAnalysisContext context, TextSpan? safeSpan)
        {
            _context = context;
            _safeSpan = safeSpan;
        }

        public override void Visit(SyntaxNode? node)
        {
            if (node is null || (_safeSpan is { } span && span.Contains(node.Span)))
            {
                return;
            }

            base.Visit(node);
        }

        public override void VisitInvocationExpression(InvocationExpressionSyntax node)
        {
            if (IsUnsafeInvocation(node))
            {
                Report(node.GetLocation());
                return;
            }

            base.VisitInvocationExpression(node);
        }

        public override void VisitMemberAccessExpression(MemberAccessExpressionSyntax node)
        {
            if (IsReferenceMember(node))
            {
                Report(node.GetLocation());
                return;
            }

            base.VisitMemberAccessExpression(node);
        }

        public override void VisitIdentifierName(IdentifierNameSyntax node)
        {
            if (node.Parent is MemberAccessExpressionSyntax)
            {
                return;
            }

            if (IsReferenceMember(node))
            {
                Report(node.GetLocation());
                return;
            }

            base.VisitIdentifierName(node);
        }

        private void Report(Location location)
        {
            _context.ReportDiagnostic(Diagnostic.Create(Rule, location));
        }

        private static bool HasPinvokeAttribute(IMethodSymbol method)
        {
            foreach (var attribute in method.GetAttributes())
            {
                if (attribute.AttributeClass?.ToDisplayString() is { } name
                    && PinvokeAttributeNames.Contains(name, StringComparer.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsDisposeBool(IMethodSymbol method)
        {
            return string.Equals(method.Name, "Dispose", StringComparison.Ordinal)
                   && method.Parameters.Length is 1
                   && method.Parameters[0].Type.SpecialType is SpecialType.System_Boolean;
        }

        private static bool IsInteropType(INamedTypeSymbol type)
        {
            return InteropTypeNames.Contains(type.ToDisplayString(), StringComparer.Ordinal);
        }

        private bool IsReferenceMember(ExpressionSyntax expression)
        {
            var symbol = _context.SemanticModel.GetSymbolInfo(expression, _context.CancellationToken).Symbol;
            var type = symbol switch
            {
                IFieldSymbol field => field.Type,
                IPropertySymbol property => property.Type,
                _ => null
            };

            return type is { IsReferenceType: true };
        }

        private bool IsUnsafeInvocation(InvocationExpressionSyntax invocation)
        {
            if (_context.SemanticModel.GetSymbolInfo(invocation, _context.CancellationToken).Symbol
                is not IMethodSymbol method
                || HasPinvokeAttribute(method)
                || IsDisposeBool(method)
                || IsInteropType(method.ContainingType))
            {
                return false;
            }

            var receiverType = ReceiverType(invocation) ?? method.ContainingType;
            return receiverType.IsReferenceType;
        }

        private ITypeSymbol? ReceiverType(InvocationExpressionSyntax invocation)
        {
            return invocation.Expression switch
            {
                MemberAccessExpressionSyntax member =>
                    _context.SemanticModel.GetTypeInfo(member.Expression, _context.CancellationToken).Type,
                IdentifierNameSyntax identifier =>
                    _context.SemanticModel.GetTypeInfo(identifier, _context.CancellationToken).Type,
                _ => null
            };
        }
    }
}
