using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Performance;

/// <summary>
///     Code fix for E128207: hoists the reported <c lang="csharp">Type</c> lookup into a local
///     declared immediately before the enclosing loop and replaces the call with the local.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(ReflectionLookupHoistCodeFixProvider))]
[Shared]
public sealed class ReflectionLookupHoistCodeFixProvider : E128CodeFixProviderBase
{
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [ReflectionLookupInLoopAnalyzer.DiagnosticId];

    /// <summary>
    ///     Fix All stays off. Each hoist picks a local name against the member, and two hoists
    ///     in one member would derive the same name from one snapshot.
    /// </summary>
    public override FixAllProvider? GetFixAllProvider()
    {
        return null;
    }

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        if (root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true)
                is not InvocationExpressionSyntax invocation)
        {
            return;
        }

        var semanticModel = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (semanticModel is null)
        {
            return;
        }

        var loop = LoopContext.FindEnclosingLoop(invocation);
        if (loop is null)
        {
            return;
        }

        var newRoot = LoopHoistHelper.TryHoistExpression(
            root,
            loop,
            invocation,
            BuildBaseNames(invocation),
            semanticModel,
            context.CancellationToken);
        if (newRoot is null)
        {
            return;
        }

        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Hoist the reflection lookup",
            nameof(ReflectionLookupHoistCodeFixProvider),
            _ => Task.FromResult(context.Document.WithSyntaxRoot(newRoot)));
    }

    private static IReadOnlyList<string> BuildBaseNames(InvocationExpressionSyntax invocation)
    {
        if (invocation.Expression is not MemberAccessExpressionSyntax access)
        {
            return ["member"];
        }

        var methodName = access.Name.Identifier.ValueText;
        return [char.ToLowerInvariant(methodName[0]) + methodName.Substring(1), "member"];
    }
}
