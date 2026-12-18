using System.Collections.Immutable;
using System.Composition;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Reliability;

/// <summary>
///     Code fix for E128412: adds a <c lang="csharp">null</c> default value to a nullable
///     constructor parameter that has no default. The fix registers only when every parameter
///     after the reported one already has a default value or the reported one is last.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(RequiredJsonConstructorParameterCodeFixProvider))]
[Shared]
public sealed class RequiredJsonConstructorParameterCodeFixProvider : E128CodeFixProviderBase
{
    private const string Title = "Add null default value";

    /// <inheritdoc />
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [RequiredJsonConstructorParameterAnalyzer.DiagnosticId];

    /// <inheritdoc />
    protected override Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        var node = root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true);
        var parameter = node as ParameterSyntax ?? node.FirstAncestorOrSelf<ParameterSyntax>();

        if (parameter is null
            || parameter.Default is not null
            || parameter.Type is null
            || parameter.Modifiers.Any()
            || parameter.Parent is not ParameterListSyntax parameterList)
        {
            return Task.CompletedTask;
        }

        var index = parameterList.Parameters.IndexOf(parameter);
        if (index < 0 || !AllFollowingParametersHaveDefaults(parameterList, index + 1))
        {
            return Task.CompletedTask;
        }

        var equals = SyntaxFactory.Token(SyntaxKind.EqualsToken)
            .WithLeadingTrivia(SyntaxFactory.Space)
            .WithTrailingTrivia(SyntaxFactory.Space);
        var defaultValue = SyntaxFactory.EqualsValueClause(
            equals,
            SyntaxFactory.LiteralExpression(SyntaxKind.NullLiteralExpression));
        var newRoot = root.ReplaceNode(parameter, parameter.WithDefault(defaultValue));

        CodeFixRegistration.Register(
            context,
            diagnostic,
            Title,
            nameof(RequiredJsonConstructorParameterCodeFixProvider),
            _ => Task.FromResult(context.Document.WithSyntaxRoot(newRoot)));

        return Task.CompletedTask;
    }

    private static bool AllFollowingParametersHaveDefaults(ParameterListSyntax parameterList, int startIndex)
    {
        for (var i = startIndex; i < parameterList.Parameters.Count; i++)
        {
            if (parameterList.Parameters[i].Default is null)
            {
                return false;
            }
        }

        return true;
    }
}
