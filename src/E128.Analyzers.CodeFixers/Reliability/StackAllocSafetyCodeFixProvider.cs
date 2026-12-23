using System;
using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Reliability;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(StackAllocSafetyCodeFixProvider))]
[Shared]
public sealed class StackAllocSafetyCodeFixProvider : E128CodeFixProviderBase
{
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [StackAllocSafetyAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        var node = root.FindNode(diagnostic.Location.SourceSpan);

        if (node is not StackAllocArrayCreationExpressionSyntax stackAlloc
            || stackAlloc.Parent is not EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax variable }
            || variable.Parent is not VariableDeclarationSyntax { Type: PointerTypeSyntax pointerType, Variables.Count: 1 }
            || LoopContext.IsWithinLoopInSameFunction(stackAlloc))
        {
            return;
        }

        var semanticModel = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (semanticModel is null || !IsIndexOnly(semanticModel, variable.Identifier.ValueText, stackAlloc))
        {
            return;
        }

        CodeFixRegistration.Register(context, diagnostic, "Assign the buffer to a Span", nameof(StackAllocSafetyCodeFixProvider), _ => Task.FromResult(ApplyFix(context.Document, root, pointerType)));
    }

    private static Document ApplyFix(
        Document document,
        SyntaxNode root,
        PointerTypeSyntax pointerType)
    {
        var spanType = SyntaxFactory.GenericName(
            SyntaxFactory.Identifier("Span"),
            SyntaxFactory.TypeArgumentList(
                SyntaxFactory.SingletonSeparatedList(pointerType.ElementType)));

        var newRoot = root.ReplaceNode(pointerType, spanType.WithTriviaFrom(pointerType));
        return document.WithSyntaxRoot(UsingDirectives.AddIfMissing(newRoot, "System"));
    }

    private static bool IsIndexOnly(SemanticModel semanticModel, string variableName, SyntaxNode stackAlloc)
    {
        var intType = semanticModel.Compilation.GetSpecialType(SpecialType.System_Int32);

        var scope = stackAlloc
            .Ancestors()
            .FirstOrDefault(static ancestor => ancestor is BlockSyntax or ArrowExpressionClauseSyntax);

        if (scope is null)
        {
            return false;
        }

        foreach (var identifier in scope.DescendantNodes().OfType<IdentifierNameSyntax>())
        {
            if (!string.Equals(identifier.Identifier.ValueText, variableName, StringComparison.Ordinal))
            {
                continue;
            }

            if (identifier.Parent is not ElementAccessExpressionSyntax elementAccess
                || elementAccess.Expression != identifier
                || elementAccess.Parent is PrefixUnaryExpressionSyntax prefix && prefix.IsKind(SyntaxKind.AddressOfExpression)
                || !IndexConvertsToInt(semanticModel, elementAccess, intType))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IndexConvertsToInt(SemanticModel semanticModel, ElementAccessExpressionSyntax elementAccess, ITypeSymbol intType)
    {
        var arguments = elementAccess.ArgumentList.Arguments;

        return arguments.Count is 1
            && semanticModel.ClassifyConversion(arguments[0].Expression, intType).IsImplicit;
    }
}
