using System;
using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Reliability;

/// <summary>
///     Code fix for E128194: removes the argument that selects the unsynchronized
///     <c lang="csharp">Lazy&lt;T&gt;</c> mode, so the constructor uses its thread-safe default. The
///     reported argument is the <c lang="csharp">LazyThreadSafetyMode.None</c> value or the
///     <c lang="csharp">isThreadSafe: false</c> flag the analyzer bound to the constructor parameter.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(LazyFieldThreadSafetyCodeFixProvider))]
[Shared]
public sealed class LazyFieldThreadSafetyCodeFixProvider : E128CodeFixProviderBase
{
    private const string ThreadSafeParameterName = "isThreadSafe";

    public override ImmutableArray<string> FixableDiagnosticIds =>
        [LazyFieldThreadSafetyAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];

        if (root.FindNode(diagnostic.Location.SourceSpan) is not VariableDeclaratorSyntax declarator
            || declarator.Initializer?.Value is not BaseObjectCreationExpressionSyntax creation
            || creation.ArgumentList is not { Arguments.Count: > 0 })
        {
            return;
        }

        var semanticModel = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (semanticModel is null
            || semanticModel.GetOperation(creation, context.CancellationToken) is not IObjectCreationOperation creationOperation
            || FindNonCompliantArgument(creationOperation, semanticModel, context.CancellationToken) is not { } argument)
        {
            return;
        }

        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Use the default thread-safe mode",
            nameof(LazyFieldThreadSafetyCodeFixProvider),
            ct => RemoveArgumentAsync(context.Document, argument, ct));
    }

    /// <summary>
    ///     Returns the argument that selects the unsynchronized mode. The argument binds by
    ///     parameter, so a positional and a named form both match.
    /// </summary>
    private static ArgumentSyntax? FindNonCompliantArgument(
        IObjectCreationOperation creation,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        foreach (var argument in creation.Arguments)
        {
            if (argument.Parameter is not { } parameter || argument.Syntax is not ArgumentSyntax syntax)
            {
                continue;
            }

            if (IsModeType(parameter.Type)
                && IsNoneMode(syntax, parameter.Type, semanticModel, cancellationToken))
            {
                return syntax;
            }


            if (string.Equals(parameter.Name, ThreadSafeParameterName, StringComparison.Ordinal)
                && argument.Value.ConstantValue is { HasValue: true, Value: false })
            {
                return syntax;
            }
        }

        return null;
    }

    private static bool IsNoneMode(
        ArgumentSyntax argument,
        ITypeSymbol modeType,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (semanticModel.GetSymbolInfo(argument.Expression, cancellationToken).Symbol is IFieldSymbol noneField
            && string.Equals(noneField.Name, "None", StringComparison.Ordinal)
            && IsModeType(noneField.ContainingType))
        {
            return true;
        }

        return FindNoneValue(modeType) is { } noneValue
               && semanticModel.GetConstantValue(argument.Expression, cancellationToken)
                   is { HasValue: true, Value: int mode }
               && mode == noneValue;
    }

    private static bool IsModeType(ITypeSymbol type)
    {
        return type is INamedTypeSymbol named
               && string.Equals(named.Name, "LazyThreadSafetyMode", StringComparison.Ordinal)
               && string.Equals(named.ContainingNamespace?.ToDisplayString(), "System.Threading", StringComparison.Ordinal);
    }

    private static int? FindNoneValue(ITypeSymbol type)
    {
        if (type is not INamedTypeSymbol named)
        {
            return null;
        }

        foreach (var member in named.GetMembers("None"))
        {
            if (member is IFieldSymbol { IsConst: true, ConstantValue: int value })
            {
                return value;
            }
        }

        return null;
    }

    private static async Task<Document> RemoveArgumentAsync(
        Document document,
        ArgumentSyntax argument,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null
            || root.FindNode(argument.Span) is not { } node
            || node.FirstAncestorOrSelf<ArgumentSyntax>() is not { } current
            || current.Parent is not ArgumentListSyntax argumentList)
        {
            return document;
        }

        var replaced = root.ReplaceNode(
            argumentList,
            argumentList.WithArguments(argumentList.Arguments.Remove(current)));

        return replaced is null ? document : document.WithSyntaxRoot(replaced);
    }
}
