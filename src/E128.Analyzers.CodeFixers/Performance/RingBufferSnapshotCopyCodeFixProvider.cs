using System;
using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Performance;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(RingBufferSnapshotCopyCodeFixProvider))]
[Shared]
public sealed class RingBufferSnapshotCopyCodeFixProvider : E128CodeFixProviderBase
{
    private const string LoopIndentation = "    ";

    public override ImmutableArray<string> FixableDiagnosticIds =>
        [RingBufferSnapshotCopyAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        if (root.FindNode(diagnostic.Location.SourceSpan) is not ForStatementSyntax loop
            || loop.ContainsDirectives)
        {
            return;
        }

        var rootAndModel = await FixSyntax.GetRootAndSemanticModelAsync(context.Document, context.CancellationToken).ConfigureAwait(false);
        if (rootAndModel is null)
        {
            return;
        }

        var semanticModel = rootAndModel.Value.SemanticModel;
        if (RingBufferSnapshotCopyAnalyzer.TryMatch(loop, semanticModel, context.CancellationToken) is not
            {
                Bindings:
                {
                    CancellationReceiver: IdentifierNameSyntax token,
                    IndexSymbol: { RefKind: RefKind.None, Type.SpecialType: SpecialType.System_Int32 } index,
                    TargetSymbol: { } target,
                },
            } match
            || !PreservesBehavior(match.Loop, token, index, target, ScopeOf(loop, root), semanticModel, context.CancellationToken))
        {
            return;
        }

        var arrayPrefix = IsSystemArrayInScope(loop, semanticModel) ? string.Empty : "global::System.";
        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Copy ring-buffer segments with List<T>.CopyTo and Array.Reverse",
            nameof(RingBufferSnapshotCopyCodeFixProvider),
            _ => Task.FromResult(ApplyFix(context.Document, root, match, token.Identifier.Text, arrayPrefix)));
    }

    private static SyntaxNode ScopeOf(ForStatementSyntax loop, SyntaxNode root)
    {
        return loop.FirstAncestorOrSelf<MemberDeclarationSyntax>(static member => member is not GlobalStatementSyntax) ?? root;
    }

    private static bool IsSystemArrayInScope(ForStatementSyntax loop, SemanticModel model)
    {
        foreach (var symbol in model.LookupSymbols(loop.SpanStart, name: "Array"))
        {
            if (symbol is not INamedTypeSymbol { SpecialType: SpecialType.System_Array })
            {
                return false;
            }
        }

        return true;
    }

    private static bool PreservesBehavior(
        ForStatementSyntax loop,
        IdentifierNameSyntax token,
        ILocalSymbol index,
        ILocalSymbol target,
        SyntaxNode scope,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        return IsIntCounter(loop, model, cancellationToken)
               && IsStableToken(token, scope, model, cancellationToken)
               && !IsObservedOutsideLoop(loop, index, scope, model, cancellationToken)
               && HasExactArrayType(target, scope, model, cancellationToken);
    }

    private static bool IsIntCounter(ForStatementSyntax loop, SemanticModel model, CancellationToken cancellationToken)
    {
        return loop.Declaration is { Variables.Count: 1 } declaration
               && model.GetDeclaredSymbol(declaration.Variables[0], cancellationToken) is ILocalSymbol { Type.SpecialType: SpecialType.System_Int32 };
    }

    private static bool HasExactArrayType(
        ILocalSymbol target,
        SyntaxNode scope,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        foreach (var node in scope.DescendantNodes())
        {
            if (CreationAssignedTo(node, target, model, cancellationToken) is { } creation
                && !SymbolEqualityComparer.Default.Equals(model.GetTypeInfo(creation, cancellationToken).Type, target.Type))
            {
                return false;
            }
        }

        return true;
    }

    private static ArrayCreationExpressionSyntax? CreationAssignedTo(
        SyntaxNode node,
        ILocalSymbol target,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        if (node is VariableDeclaratorSyntax { Initializer.Value: ArrayCreationExpressionSyntax initial } declarator)
        {
            return SymbolEqualityComparer.Default.Equals(model.GetDeclaredSymbol(declarator, cancellationToken), target)
                ? initial
                : null;
        }

        return node is AssignmentExpressionSyntax { Left: IdentifierNameSyntax left, Right: ArrayCreationExpressionSyntax assigned }
               && SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(left, cancellationToken).Symbol, target)
            ? assigned
            : null;
    }

    private static bool IsStableToken(
        IdentifierNameSyntax name,
        SyntaxNode scope,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        return model.GetSymbolInfo(name, cancellationToken).Symbol switch
        {
            IFieldSymbol field => field.IsReadOnly,
            IParameterSymbol { RefKind: RefKind.None } parameter => !IsWritten(parameter, scope, model, cancellationToken),
            ILocalSymbol { RefKind: RefKind.None } local => !IsWritten(local, scope, model, cancellationToken),
            _ => false,
        };
    }

    private static bool IsWritten(
        ISymbol symbol,
        SyntaxNode scope,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        foreach (var node in scope.DescendantNodes())
        {
            var written = node switch
            {
                AssignmentExpressionSyntax assignment => assignment.Left,
                ArgumentSyntax argument when !argument.RefKindKeyword.IsKind(SyntaxKind.None) => argument.Expression,
                RefExpressionSyntax reference => reference.Expression,
                _ => null,
            };
            if (written is not null && Mentions(written, symbol, model, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    private static bool Mentions(
        SyntaxNode node,
        ISymbol symbol,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        foreach (var name in node.DescendantNodesAndSelf())
        {
            if (name is IdentifierNameSyntax identifier
                && string.Equals(identifier.Identifier.ValueText, symbol.Name, StringComparison.Ordinal)
                && SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(identifier, cancellationToken).Symbol, symbol))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsObservedOutsideLoop(
        ForStatementSyntax loop,
        ILocalSymbol index,
        SyntaxNode scope,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        foreach (var node in scope.DescendantNodes())
        {
            if (node is IdentifierNameSyntax identifier
                && !loop.Span.Contains(identifier.Span)
                && string.Equals(identifier.Identifier.ValueText, index.Name, StringComparison.Ordinal)
                && SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(identifier, cancellationToken).Symbol, index))
            {
                return true;
            }
        }

        return false;
    }

    private static Document ApplyFix(
        Document document,
        SyntaxNode root,
        RingBufferSnapshotCopyMatch match,
        string token,
        string arrayPrefix)
    {
        var loop = match.Loop;
        var indent = FixSyntax.TrailingWhitespace(loop.GetLeadingTrivia()).ToString();
        var newline = LineBreak(loop);
        var scope = ScopeOf(loop, root);
        var startName = FixSyntax.UniqueName(scope, "start");
        var firstCountName = FixSyntax.UniqueName(scope, "first");
        var inner = indent + LoopIndentation;

        var text =
            "if (" + match.Bound + " > 0 && !" + token + ".CanBeCanceled"
            + " && " + match.Source + " is not null && " + match.Size + " == " + match.Source + ".Count"
            + " && " + match.Bound + " <= " + match.Size + " && " + match.Index + " < " + match.Size
            + " && " + match.Target + " is not null && " + match.Target + ".Length == " + match.Bound + ")" + newline
            + indent + "{" + newline
            + inner + "var " + startName + " = (" + match.Index + " < 0 ? " + match.Size + " : " + match.Index + " + 1) - " + match.Bound + ";" + newline
            + inner + "if (" + startName + " >= 0)" + newline
            + inner + "{" + newline
            + inner + "    " + match.Source + ".CopyTo(" + startName + ", " + match.Target + ", 0, " + match.Bound + ");" + newline
            + inner + "}" + newline
            + inner + "else" + newline
            + inner + "{" + newline
            + inner + "    " + startName + " += " + match.Size + ";" + newline
            + inner + "    var " + firstCountName + " = " + match.Size + " - " + startName + ";" + newline
            + inner + "    " + match.Source + ".CopyTo(" + startName + ", " + match.Target + ", 0, " + firstCountName + ");" + newline
            + inner + "    " + match.Source + ".CopyTo(0, " + match.Target + ", " + firstCountName + ", " + match.Bound + " - " + firstCountName + ");" + newline
            + inner + "}" + newline
            + inner + arrayPrefix + "Array.Reverse(" + match.Target + ");" + newline
            + indent + "}" + newline
            + indent + "else" + newline
            + indent + "{" + newline
            + inner + Indent(loop.WithoutTrivia().ToFullString()) + newline
            + indent + "}";

        var replacement = SyntaxFactory.ParseStatement(text)
            .WithLeadingTrivia(loop.GetLeadingTrivia())
            .WithTrailingTrivia(loop.GetTrailingTrivia());
        var newRoot = root.ReplaceNode(loop, replacement);
        return document.WithSyntaxRoot(UsingDirectives.AddIfMissing(newRoot, "System"));
    }

    private static string Indent(string statement)
    {
        var lines = statement.Split('\n');
        for (var i = 1; i < lines.Length; i++)
        {
            if (lines[i].Trim('\r').Length > 0)
            {
                lines[i] = LoopIndentation + lines[i];
            }
        }

        return string.Join("\n", lines);
    }

    private static string LineBreak(SyntaxNode node)
    {
        foreach (var trivia in node.GetTrailingTrivia())
        {
            if (trivia.IsKind(SyntaxKind.EndOfLineTrivia))
            {
                return trivia.ToString();
            }
        }

        foreach (var trivia in node.GetLeadingTrivia())
        {
            if (trivia.IsKind(SyntaxKind.EndOfLineTrivia))
            {
                return trivia.ToString();
            }
        }

        return "\n";
    }
}
