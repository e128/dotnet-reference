using System.Collections.Immutable;
using System.Composition;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Performance;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(DecimalGetBitsSpanCodeFixProvider))]
[Shared]
public sealed class DecimalGetBitsSpanCodeFixProvider : E128CodeFixProviderBase
{
    public override ImmutableArray<string> FixableDiagnosticIds => [DecimalGetBitsAllocationAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        if (root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true) is not InvocationExpressionSyntax invocation)
        {
            return;
        }

        var model = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (model is null || !TryBuildPlan(invocation, model, context.CancellationToken, out var plan) || plan is null)
        {
            return;
        }

        var resolved = plan;
        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Use the Span<int> overload with stackalloc",
            nameof(DecimalGetBitsSpanCodeFixProvider),
            _ => Task.FromResult(context.Document.WithSyntaxRoot(
                root.ReplaceNode(resolved.Statement, new SyntaxNode[] { FirstStatement(resolved), SecondStatement(resolved) }))));
    }

    private static bool TryBuildPlan(
        InvocationExpressionSyntax invocation,
        SemanticModel model,
        CancellationToken cancellationToken,
        out Plan? plan)
    {
        plan = null;
        var decimalType = model.Compilation.GetTypeByMetadataName(DecimalGetBitsAllocationAnalyzer.DecimalMetadataName);
        if (model.GetOperation(invocation, cancellationToken) is not IInvocationOperation operation
            || !DecimalGetBitsAllocationAnalyzer.IsAllocatingGetBits(operation, decimalType)
            || !DecimalGetBitsAllocationAnalyzer.HasSpanOverload(model.Compilation, decimalType)
            || !TryGetTarget(invocation, model, cancellationToken, out var target)
            || target is null
            || LoopContext.IsWithinAnyLoop(target.Statement)
            || IsAsyncOrIteratorContext(target.Statement)
            || HasDirectiveOrComment(target.Statement)
            || !UsagesStayOnBuffer(target.Statement, target.Local, model, cancellationToken))
        {
            return false;
        }

        var indent = FixSyntax.TrailingWhitespace(target.Statement.GetLeadingTrivia()).ToString();
        plan = new Plan(target.Statement, target.Declarator, target.Initializer, invocation, target.Argument, target.Local.Name, indent);
        return true;
    }

    private static bool TryGetTarget(
        InvocationExpressionSyntax invocation,
        SemanticModel model,
        CancellationToken cancellationToken,
        [NotNullWhen(true)] out Target? target)
    {
        target = null;
        if (!TryGetCallShape(invocation, out var argument, out var declarator, out var initializer, out var statement)
            || model.GetDeclaredSymbol(declarator, cancellationToken) is not ILocalSymbol local)
        {
            return false;
        }

        target = new Target(statement, declarator, initializer, argument, local);
        return true;
    }

    private static bool TryGetCallShape(
        InvocationExpressionSyntax invocation,
        [NotNullWhen(true)] out ArgumentSyntax? argument,
        [NotNullWhen(true)] out VariableDeclaratorSyntax? declarator,
        [NotNullWhen(true)] out EqualsValueClauseSyntax? initializer,
        [NotNullWhen(true)] out LocalDeclarationStatementSyntax? statement)
    {
        argument = null;
        declarator = null;
        initializer = null;
        statement = null;
        if (invocation.ArgumentList.Arguments.Count is not 1
            || invocation.ArgumentList.Arguments[0] is not { NameColon: null } foundArgument
            || !foundArgument.RefKindKeyword.IsKind(SyntaxKind.None)
            || invocation.Parent is not EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax foundDeclarator } foundInitializer
            || foundDeclarator.Parent is not VariableDeclarationSyntax declaration
            || !IsLocalDeclaration(declaration, out statement))
        {
            return false;
        }

        argument = foundArgument;
        declarator = foundDeclarator;
        initializer = foundInitializer;
        return true;
    }

    private static bool IsLocalDeclaration(
        VariableDeclarationSyntax declaration,
        [NotNullWhen(true)] out LocalDeclarationStatementSyntax? statement)
    {
        statement = declaration.Parent as LocalDeclarationStatementSyntax;
        return statement is not null
               && declaration.Variables.Count is 1
               && declaration.Type is IdentifierNameSyntax typeName
               && string.Equals(typeName.Identifier.ValueText, "var", System.StringComparison.Ordinal)
               && statement.Modifiers.Count is 0
               && statement.UsingKeyword.RawKind is 0
               && statement.Parent is BlockSyntax or SwitchSectionSyntax;
    }

    private static bool IsAsyncOrIteratorContext(StatementSyntax statement)
    {
        foreach (var ancestor in statement.Ancestors())
        {
            if (ancestor is AnonymousFunctionExpressionSyntax lambda && IsAsyncLambda(lambda))
            {
                return true;
            }

            if (ancestor is LocalFunctionStatementSyntax localFunction
                && (HasAsyncModifier(localFunction.Modifiers) || ContainsYield(localFunction.Body)))
            {
                return true;
            }

            if (ancestor is BaseMethodDeclarationSyntax method)
            {
                return HasAsyncModifier(method.Modifiers) || ContainsYield(method.Body);
            }
        }

        return false;
    }

    private static bool HasAsyncModifier(SyntaxTokenList modifiers)
    {
        foreach (var modifier in modifiers)
        {
            if (modifier.IsKind(SyntaxKind.AsyncKeyword))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsAsyncLambda(AnonymousFunctionExpressionSyntax lambda)
    {
        return lambda switch
        {
            ParenthesizedLambdaExpressionSyntax parenthesized => parenthesized.AsyncKeyword.IsKind(SyntaxKind.AsyncKeyword),
            SimpleLambdaExpressionSyntax simple => simple.AsyncKeyword.IsKind(SyntaxKind.AsyncKeyword),
            AnonymousMethodExpressionSyntax anonymous => anonymous.AsyncKeyword.IsKind(SyntaxKind.AsyncKeyword),
            _ => false
        };
    }

    private static bool ContainsYield(SyntaxNode? body)
    {
        if (body is null)
        {
            return false;
        }

        foreach (var node in body.DescendantNodes(static node => node is not AnonymousFunctionExpressionSyntax
                                                                     and not LocalFunctionStatementSyntax))
        {
            if (node is YieldStatementSyntax)
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasDirectiveOrComment(LocalDeclarationStatementSyntax statement)
    {
        foreach (var trivia in statement.GetLeadingTrivia())
        {
            if (IsDirectiveOrComment(trivia))
            {
                return true;
            }
        }

        foreach (var trivia in statement.GetTrailingTrivia())
        {
            if (IsDirectiveOrComment(trivia))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsDirectiveOrComment(SyntaxTrivia trivia)
    {
        return trivia.IsDirective
               || trivia.IsKind(SyntaxKind.SingleLineCommentTrivia)
               || trivia.IsKind(SyntaxKind.MultiLineCommentTrivia);
    }

    private static bool UsagesStayOnBuffer(
        LocalDeclarationStatementSyntax statement,
        ILocalSymbol local,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        var scope = statement.FirstAncestorOrSelf<SyntaxNode>(static node =>
            node is BaseMethodDeclarationSyntax or AccessorDeclarationSyntax or LocalFunctionStatementSyntax or AnonymousFunctionExpressionSyntax)
                    ?? statement.SyntaxTree.GetRoot(cancellationToken);

        foreach (var node in scope.DescendantNodes())
        {
            if (node is not IdentifierNameSyntax identifier
                || !IsReferenceTo(identifier, local, model, cancellationToken))
            {
                continue;
            }

            if (IsCaptured(identifier, scope) || !IsAllowedUsage(identifier))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsReferenceTo(
        IdentifierNameSyntax identifier,
        ILocalSymbol local,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        return model.GetSymbolInfo(identifier, cancellationToken).Symbol is ILocalSymbol resolved
               && SymbolEqualityComparer.Default.Equals(resolved, local);
    }

    private static bool IsCaptured(SyntaxNode identifier, SyntaxNode scope)
    {
        foreach (var ancestor in identifier.Ancestors())
        {
            if (ReferenceEquals(ancestor, scope))
            {
                return false;
            }

            if (ancestor is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsAllowedUsage(IdentifierNameSyntax identifier)
    {
        return identifier.Parent switch
        {
            ElementAccessExpressionSyntax element when ReferenceEquals(element.Expression, identifier) => true,
            MemberAccessExpressionSyntax member when ReferenceEquals(member.Expression, identifier)
                                                     && string.Equals(
                                                         member.Name.Identifier.ValueText,
                                                         "Length",
                                                         System.StringComparison.Ordinal) => true,
            _ => false
        };
    }

    private static string FindLineBreak(StatementSyntax statement)
    {
        foreach (var trivia in statement.GetTrailingTrivia())
        {
            if (trivia.IsKind(SyntaxKind.EndOfLineTrivia))
            {
                return trivia.ToString();
            }
        }

        return "\n";
    }

    private static LocalDeclarationStatementSyntax FirstStatement(Plan plan)
    {
        var stackAlloc = SyntaxFactory.ParseExpression("stackalloc int[4]")
            .WithTriviaFrom(plan.Initializer.Value);
        var declarator = plan.Declarator.WithInitializer(plan.Initializer.WithValue(stackAlloc));
        var type = SyntaxFactory.ParseTypeName("System.Span<int>")
            .WithTriviaFrom(plan.Statement.Declaration.Type);
        var declaration = plan.Statement.Declaration
            .WithType(type)
            .WithVariables(SyntaxFactory.SingletonSeparatedList(declarator));
        return plan.Statement
            .WithDeclaration(declaration)
            .WithTrailingTrivia(SyntaxFactory.EndOfLine(FindLineBreak(plan.Statement)));
    }

    private static ExpressionStatementSyntax SecondStatement(Plan plan)
    {
        var arguments = SyntaxFactory.SeparatedList<ArgumentSyntax>(
            new SyntaxNodeOrToken[]
            {
                SyntaxFactory.Argument(plan.Argument.Expression.WithoutLeadingTrivia().WithoutTrailingTrivia()),
                SyntaxFactory.Token(SyntaxKind.CommaToken).WithTrailingTrivia(SyntaxFactory.Space),
                SyntaxFactory.Argument(SyntaxFactory.IdentifierName(plan.LocalName))
            });
        var invocation = plan.Invocation.WithArgumentList(SyntaxFactory.ArgumentList(arguments));

        return SyntaxFactory.ExpressionStatement(invocation)
            .WithLeadingTrivia(SyntaxFactory.Whitespace(plan.Indent))
            .WithTrailingTrivia(plan.Statement.GetTrailingTrivia());
    }

    private sealed class Target(
        LocalDeclarationStatementSyntax statement,
        VariableDeclaratorSyntax declarator,
        EqualsValueClauseSyntax initializer,
        ArgumentSyntax argument,
        ILocalSymbol local)
    {
        internal LocalDeclarationStatementSyntax Statement { get; } = statement;

        internal VariableDeclaratorSyntax Declarator { get; } = declarator;

        internal EqualsValueClauseSyntax Initializer { get; } = initializer;

        internal ArgumentSyntax Argument { get; } = argument;

        internal ILocalSymbol Local { get; } = local;
    }

    private sealed class Plan(
        LocalDeclarationStatementSyntax statement,
        VariableDeclaratorSyntax declarator,
        EqualsValueClauseSyntax initializer,
        InvocationExpressionSyntax invocation,
        ArgumentSyntax argument,
        string localName,
        string indent)
    {
        internal LocalDeclarationStatementSyntax Statement { get; } = statement;

        internal VariableDeclaratorSyntax Declarator { get; } = declarator;

        internal EqualsValueClauseSyntax Initializer { get; } = initializer;

        internal InvocationExpressionSyntax Invocation { get; } = invocation;

        internal ArgumentSyntax Argument { get; } = argument;

        internal string LocalName { get; } = localName;

        internal string Indent { get; } = indent;
    }
}
