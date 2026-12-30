using System.Collections.Immutable;
using System.Composition;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Performance;

/// <summary>
///     Code fix for E128462: replaces <c lang="csharp">Encoding.UTF8.GetBytes(JsonSerializer.Serialize(...))</c>
///     with <c lang="csharp">JsonSerializer.SerializeToUtf8Bytes(...)</c> and keeps the arguments and
///     type arguments.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(Utf8JsonRoundTripCodeFixProvider))]
[Shared]
public sealed class Utf8JsonRoundTripCodeFixProvider : E128CodeFixProviderBase
{
    public override ImmutableArray<string> FixableDiagnosticIds => [Utf8JsonRoundTripAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];

        if (root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true)
                is not InvocationExpressionSyntax getBytes
            || getBytes.ContainsDirectives
            || getBytes.ArgumentList.Arguments.Count is not 1
            || getBytes.ArgumentList.Arguments[0].Expression is not InvocationExpressionSyntax serialize
            || GetName(serialize) is not { } name)
        {
            return;
        }

        var renamed = name.WithIdentifier(
            SyntaxFactory.Identifier(Utf8JsonRoundTripAnalyzer.TwinName).WithTriviaFrom(name.Identifier));
        var replacement = serialize.ReplaceNode(name, renamed).WithTriviaFrom(getBytes);
        var model = await context.Document.GetSemanticModelAsync(context.CancellationToken);
        if (model?.GetSymbolInfo(serialize, context.CancellationToken).Symbol is not IMethodSymbol original
            || model.GetSpeculativeSymbolInfo(getBytes.SpanStart, replacement, SpeculativeBindingOption.BindAsExpression)
                .Symbol is not IMethodSymbol target
            || !SymbolEqualityComparer.Default.Equals(original.ContainingType, target.ContainingType))
        {
            return;
        }

        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Use JsonSerializer.SerializeToUtf8Bytes",
            Utf8JsonRoundTripAnalyzer.DiagnosticId,
            _ => Task.FromResult(context.Document.WithSyntaxRoot(root.ReplaceNode(getBytes, replacement))));
    }

    private static SimpleNameSyntax? GetName(InvocationExpressionSyntax serialize)
    {
        return serialize.Expression switch
        {
            MemberAccessExpressionSyntax access => access.Name,
            SimpleNameSyntax simple => simple,
            _ => null,
        };
    }
}
