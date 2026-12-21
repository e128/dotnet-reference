using System;
using System.Collections.Immutable;
using System.Composition;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Reliability;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(CacheFileWrittenInPlaceCodeFixProvider))]
[Shared]
public sealed class CacheFileWrittenInPlaceCodeFixProvider : E128CodeFixProviderBase
{
    private const string Title = "Write through a temp file and commit atomically";

    private const string EquivalenceKey = nameof(CacheFileWrittenInPlaceCodeFixProvider);

    private const int MinimumWriteArgumentCount = 2;

    private static readonly ImmutableArray<string> TempNameCandidates = ["cacheTemp", "__cacheTemp", "__cacheTempPath"];

    public override ImmutableArray<string> FixableDiagnosticIds =>
        [CacheFileWrittenInPlaceAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var semanticModel = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (semanticModel is null || !CacheFileAtomicWriteSupport.HasAtomicMoveApi(semanticModel.Compilation))
        {
            return;
        }

        var plan = BuildPlan(context, root, semanticModel);
        if (plan is null)
        {
            return;
        }

        CodeFixRegistration.Register(
            context,
            context.Diagnostics[0],
            Title,
            EquivalenceKey,
            ct => ApplyAsync(context.Document, plan, ct));
    }

    private static FixPlan? BuildPlan(
        CodeFixContext context,
        SyntaxNode root,
        SemanticModel semanticModel)
    {
        var diagnostic = context.Diagnostics[0];
        if (root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true) is not InvocationExpressionSyntax invocation)
        {
            return null;
        }

        if (!TryGetWriteMethod(invocation, semanticModel, context.CancellationToken, out var method)
            || !TryGetSimplePath(invocation, out var pathExpression))
        {
            return null;
        }

        if (!IsFixableContext(invocation, semanticModel, context.CancellationToken))
        {
            return null;
        }

        return string.Equals(method.Name, "Create", StringComparison.Ordinal)
            ? TryPlanCreate(invocation, pathExpression, semanticModel, context.CancellationToken)
            : TryPlanWriteAll(invocation, pathExpression, semanticModel);
    }

    private static bool TryGetWriteMethod(
        InvocationExpressionSyntax invocation,
        SemanticModel semanticModel,
        CancellationToken cancellationToken,
        [NotNullWhen(true)] out IMethodSymbol? method)
    {
        method = semanticModel.GetSymbolInfo(invocation, cancellationToken).Symbol as IMethodSymbol;
        return method is not null
               && TypeSymbols.IsNamed(method.ContainingType, "File", "System.IO")
               && CacheFileWrittenInPlaceAnalyzer.IsWriteMethodName(method.Name);
    }

    private static bool TryGetSimplePath(
        InvocationExpressionSyntax invocation,
        [NotNullWhen(true)] out ExpressionSyntax? pathExpression)
    {
        pathExpression = null;
        if (invocation.ArgumentList.Arguments.Count is 0
            || invocation.ArgumentList.Arguments[0].NameColon is not null)
        {
            return false;
        }

        var expression = invocation.ArgumentList.Arguments[0].Expression;
        if (!CacheFileAtomicWriteSupport.IsSimplePathExpression(expression))
        {
            return false;
        }

        pathExpression = expression;
        return true;
    }

    private static bool IsFixableContext(
        InvocationExpressionSyntax invocation,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        return CacheFileAtomicWriteSupport.FindContainingMember(invocation) is { } member
               && !CacheFileAtomicWriteSupport.HasReadOrCatch(member, semanticModel, cancellationToken);
    }

    private static FixPlan? TryPlanWriteAll(
        InvocationExpressionSyntax invocation,
        ExpressionSyntax pathExpression,
        SemanticModel semanticModel)
    {
        var statement = FindWriteStatement(invocation);
        if (statement is null
            || invocation.Expression is not MemberAccessExpressionSyntax
            || invocation.ArgumentList.Arguments.Count < MinimumWriteArgumentCount
            || CacheFileAtomicWriteSupport.HasDirectiveOrComment(statement))
        {
            return null;
        }

        var tempName = PickTempName(statement, semanticModel);
        if (tempName is null)
        {
            return null;
        }

        var awaitPrefix = statement.Expression is AwaitExpressionSyntax ? "await " : string.Empty;
        var arguments = CacheFileAtomicWriteText.BuildWriteArguments(invocation, tempName);
        var expressionText = invocation.Expression.ToString();
        var call = awaitPrefix + expressionText + "(" + arguments + ");";
        var text = CacheFileAtomicWriteText.BuildBlock(pathExpression.ToString(), tempName, call);
        return new FixPlan(
            statement,
            null,
            CacheFileAtomicWriteText.ParseBlock(text, statement, statement));
    }

    private static ExpressionStatementSyntax? FindWriteStatement(InvocationExpressionSyntax invocation)
    {
        if (invocation.Parent is ExpressionStatementSyntax direct)
        {
            return direct;
        }

        return invocation.Parent is AwaitExpressionSyntax awaitExpression
               && ReferenceEquals(awaitExpression.Expression, invocation)
               && awaitExpression.Parent is ExpressionStatementSyntax awaited
            ? awaited
            : null;
    }

    private static FixPlan? TryPlanCreate(
        InvocationExpressionSyntax invocation,
        ExpressionSyntax pathExpression,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (invocation.Parent is not EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax declarator } initializer
            || !ReferenceEquals(initializer.Value, invocation)
            || declarator.Parent is not VariableDeclarationSyntax declaration)
        {
            return null;
        }

        return declaration.Parent switch
        {
            LocalDeclarationStatementSyntax local => TryPlanCreateDeclaration(
                local,
                declaration,
                declarator,
                pathExpression,
                semanticModel,
                cancellationToken),
            UsingStatementSyntax usingStatement when ReferenceEquals(usingStatement.Declaration, declaration) =>
                TryPlanCreateStatement(
                    usingStatement,
                    declaration,
                    declarator,
                    pathExpression,
                    semanticModel,
                    cancellationToken),
            _ => null
        };
    }

    private static FixPlan? TryPlanCreateDeclaration(
        LocalDeclarationStatementSyntax declarationStatement,
        VariableDeclarationSyntax declaration,
        VariableDeclaratorSyntax declarator,
        ExpressionSyntax pathExpression,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (!IsCreateDeclarationTarget(declarationStatement, declaration)
            || !TryGetFollowingSerialize(declarationStatement, out var serialize)
            || CacheFileAtomicWriteSupport.HasDirectiveOrComment(serialize)
            || !CacheFileAtomicWriteSupport.IsOnlySerializeUse(
                serialize,
                declarator,
                semanticModel,
                cancellationToken))
        {
            return null;
        }

        var statements = CacheFileAtomicWriteSupport.GetStatements(declarationStatement.Parent);
        if (CacheFileAtomicWriteSupport.HasLaterReference(
                statements,
                statements.IndexOf(serialize) + 1,
                semanticModel.GetDeclaredSymbol(declarator, cancellationToken) as ILocalSymbol,
                semanticModel,
                cancellationToken))
        {
            return null;
        }

        var tempName = PickTempName(declarationStatement, semanticModel);
        if (tempName is null)
        {
            return null;
        }

        var usingPrefix = declarationStatement.AwaitKeyword.IsKind(SyntaxKind.AwaitKeyword)
            ? "await using"
            : "using";
        var declarationText = BuildCreateDeclaration(declaration, declarator, tempName);
        var text = CacheFileAtomicWriteText.BuildCreateBlock(
            pathExpression.ToString(),
            tempName,
            usingPrefix,
            declarationText,
            [serialize.ToString()]);
        return new FixPlan(
            declarationStatement,
            serialize,
            CacheFileAtomicWriteText.ParseBlock(text, declarationStatement, serialize));
    }

    private static bool IsCreateDeclarationTarget(
        LocalDeclarationStatementSyntax declarationStatement,
        VariableDeclarationSyntax declaration)
    {
        return declaration.Variables.Count is 1
               && declarationStatement.UsingKeyword.IsKind(SyntaxKind.UsingKeyword)
               && declarationStatement.Parent is BlockSyntax or SwitchSectionSyntax
               && !CacheFileAtomicWriteSupport.HasDirectiveOrComment(declarationStatement);
    }

    private static bool TryGetFollowingSerialize(
        LocalDeclarationStatementSyntax declarationStatement,
        [NotNullWhen(true)] out ExpressionStatementSyntax? serialize)
    {
        serialize = null;
        var statements = CacheFileAtomicWriteSupport.GetStatements(declarationStatement.Parent);
        var index = statements.IndexOf(declarationStatement);
        if (index < 0 || index + 1 >= statements.Count)
        {
            return false;
        }

        serialize = statements[index + 1] as ExpressionStatementSyntax;
        return serialize is not null;
    }

    private static FixPlan? TryPlanCreateStatement(
        UsingStatementSyntax usingStatement,
        VariableDeclarationSyntax declaration,
        VariableDeclaratorSyntax declarator,
        ExpressionSyntax pathExpression,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (declaration.Variables.Count is not 1
            || usingStatement.Statement is not BlockSyntax block
            || block.Statements.Count is 0
            || CacheFileAtomicWriteSupport.HasDirectiveOrComment(usingStatement)
            || !CacheFileAtomicWriteSupport.IsOnlySerializeUse(block, declarator, semanticModel, cancellationToken))
        {
            return null;
        }

        var tempName = PickTempName(usingStatement, semanticModel);
        if (tempName is null)
        {
            return null;
        }

        var usingPrefix = usingStatement.AwaitKeyword.IsKind(SyntaxKind.AwaitKeyword)
            ? "await using"
            : "using";
        var declarationText = BuildCreateDeclaration(declaration, declarator, tempName);
        var text = CacheFileAtomicWriteText.BuildCreateBlock(
            pathExpression.ToString(),
            tempName,
            usingPrefix,
            declarationText,
            block.Statements.Select(static statement => statement.ToFullString()));
        return new FixPlan(
            usingStatement,
            null,
            CacheFileAtomicWriteText.ParseBlock(text, usingStatement, usingStatement));
    }

    private static string BuildCreateDeclaration(
        VariableDeclarationSyntax declaration,
        VariableDeclaratorSyntax declarator,
        string tempName)
    {
        var typeText = declaration.Type.ToString();
        return typeText
               + " "
               + declarator.Identifier.Text
               + " = File.Create("
               + tempName
               + ".FullName)";
    }

    private static string? PickTempName(SyntaxNode anchor, SemanticModel semanticModel)
    {
        return LoopHoistHelper.PickUniqueName(TempNameCandidates, anchor, semanticModel);
    }

    private static async Task<Document> ApplyAsync(
        Document document,
        FixPlan plan,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null)
        {
            return document;
        }

        var newRoot = plan.Sibling is null
            ? root.ReplaceNode(plan.Anchor, plan.Replacement)
            : ReplaceWithSiblingRemoved(root, plan);
        newRoot = UsingDirectives.AddIfMissing(newRoot, "System.IO");
        return document.WithSyntaxRoot(newRoot);
    }

    private static SyntaxNode ReplaceWithSiblingRemoved(SyntaxNode root, FixPlan plan)
    {
        return plan.Anchor.Parent switch
        {
            BlockSyntax block => root.ReplaceNode(
                block,
                block.WithStatements(ReplacePair(block.Statements, block.Statements.IndexOf(plan.Anchor), plan))),
            SwitchSectionSyntax section => root.ReplaceNode(
                section,
                section.WithStatements(ReplacePair(section.Statements, section.Statements.IndexOf(plan.Anchor), plan))),
            _ => root
        };
    }

    private static SyntaxList<StatementSyntax> ReplacePair(
        SyntaxList<StatementSyntax> statements,
        int index,
        FixPlan plan)
    {
        return statements.Replace(plan.Anchor, plan.Replacement).RemoveAt(index + 1);
    }

    private sealed class FixPlan
    {
        internal FixPlan(StatementSyntax anchor, StatementSyntax? sibling, StatementSyntax replacement)
        {
            Anchor = anchor;
            Sibling = sibling;
            Replacement = replacement;
        }

        internal StatementSyntax Anchor { get; }

        internal StatementSyntax? Sibling { get; }

        internal StatementSyntax Replacement { get; }
    }
}
