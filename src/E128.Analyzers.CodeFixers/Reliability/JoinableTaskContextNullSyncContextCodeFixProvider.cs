using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Reliability;

/// <summary>
///     Code fix for E128322. The first action passes <c lang="csharp">SynchronizationContext.Current</c>
///     explicitly. That keeps the runtime behavior and removes the ambiguity. The second action
///     calls <c lang="csharp">JoinableTaskContext.CreateNoOpContext()</c> when the main thread
///     argument is null or omitted and the factory method exists.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(JoinableTaskContextNullSyncContextCodeFixProvider))]
[Shared]
public sealed class JoinableTaskContextNullSyncContextCodeFixProvider : E128CodeFixProviderBase
{
    public static string CurrentContextEquivalenceKey => "E128322.CurrentContext";

    public static string NoOpContextEquivalenceKey => "E128322.NoOpContext";

    private const string ThreadMetadataName = "System.Threading.Thread";

    private const string NoOpFactoryName = "CreateNoOpContext";

    public override ImmutableArray<string> FixableDiagnosticIds =>
        [JoinableTaskContextNullSyncContextAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        var node = root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true);
        if (node.FirstAncestorOrSelf<BaseObjectCreationExpressionSyntax>() is not { ArgumentList: { } argumentList } creation)
        {
            return;
        }

        var semanticModel = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (semanticModel is null
            || semanticModel.GetOperation(creation, context.CancellationToken) is not IObjectCreationOperation { Constructor: { } constructor } operation)
        {
            return;
        }

        var syncTypes = MetadataTypes.Find(
            semanticModel.Compilation,
            JoinableTaskContextNullSyncContextAnalyzer.SynchronizationContextMetadataName);
        if (JoinableTaskContextNullSyncContextAnalyzer.FindSynchronizationContextParameter(constructor, syncTypes) is not { } syncParameter
            || operation.Arguments.FirstOrDefault(argument => SymbolEqualityComparer.Default.Equals(argument.Parameter, syncParameter))
                is not { } syncArgument)
        {
            return;
        }

        var position = creation.SpanStart;
        var currentText = syncParameter.Type
            .WithNullableAnnotation(NullableAnnotation.NotAnnotated)
            .ToMinimalDisplayString(semanticModel, position) + ".Current";
        if (!TryGetReplacedArgument(syncArgument, out var replacedArgument))
        {
            return;
        }

        var useNamedArgument = UsesNamedArgument(argumentList, syncParameter);
        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Pass SynchronizationContext.Current explicitly",
            CurrentContextEquivalenceKey,
            cancellationToken => PassCurrentContextAsync(
                context.Document,
                creation,
                replacedArgument,
                currentText,
                useNamedArgument ? syncParameter.Name : null,
                cancellationToken));

        if (BuildFactoryText(semanticModel, constructor, operation, position) is { } factoryText)
        {
            CodeFixRegistration.Register(
                context,
                diagnostic,
                "Use JoinableTaskContext.CreateNoOpContext",
                NoOpContextEquivalenceKey,
                cancellationToken => ReplaceCreationAsync(context.Document, creation, factoryText, cancellationToken));
        }
    }

    private static bool TryGetReplacedArgument(IArgumentOperation syncArgument, out ExpressionSyntax? replacedArgument)
    {
        var isDefault = syncArgument.ArgumentKind is ArgumentKind.DefaultValue;
        replacedArgument = isDefault
            ? null
            : JoinableTaskContextNullSyncContextAnalyzer.UnwrapImplicit(syncArgument.Value).Syntax as ExpressionSyntax;
        return isDefault || replacedArgument is not null;
    }

    private static bool UsesNamedArgument(ArgumentListSyntax argumentList, IParameterSymbol syncParameter)
    {
        return !argumentList.Arguments.All(static argument => argument.NameColon is null)
               || argumentList.Arguments.Count != syncParameter.Ordinal;
    }

    private static string? BuildFactoryText(
        SemanticModel semanticModel,
        IMethodSymbol constructor,
        IObjectCreationOperation operation,
        int position)
    {
        var contextType = constructor.ContainingType;
        var thread = semanticModel.Compilation.GetTypeByMetadataName(ThreadMetadataName);
        var threadParameter = constructor.Parameters.FirstOrDefault(parameter => SymbolEqualityComparer.Default.Equals(parameter.Type, thread));
        if (threadParameter is null
            || operation.Arguments.FirstOrDefault(argument => SymbolEqualityComparer.Default.Equals(argument.Parameter, threadParameter))
                is not { } threadArgument)
        {
            return null;
        }

        var threadIsNull = threadArgument.ArgumentKind is ArgumentKind.DefaultValue
            ? threadParameter.HasExplicitDefaultValue && threadParameter.ExplicitDefaultValue is null
            : JoinableTaskContextNullSyncContextAnalyzer.IsNullConstant(threadArgument.Value);
        var hasFactory = contextType.GetMembers(NoOpFactoryName)
            .OfType<IMethodSymbol>()
            .Any(method => method is { IsStatic: true, DeclaredAccessibility: Accessibility.Public, Parameters.IsEmpty: true }
                           && SymbolEqualityComparer.Default.Equals(method.ReturnType, contextType));
        return threadIsNull && hasFactory
            ? contextType.ToMinimalDisplayString(semanticModel, position) + "." + NoOpFactoryName + "()"
            : null;
    }

    private static async Task<Document> PassCurrentContextAsync(
        Document document,
        BaseObjectCreationExpressionSyntax creation,
        ExpressionSyntax? replacedArgument,
        string currentText,
        string? argumentName,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null)
        {
            return document;
        }

        if (replacedArgument is not null)
        {
            var current = SyntaxFactory.ParseExpression(currentText).WithTriviaFrom(replacedArgument);
            return document.WithSyntaxRoot(root.ReplaceNode(replacedArgument, current));
        }

        if (creation.ArgumentList is not { } argumentList)
        {
            return document;
        }

        var text = argumentName is null ? currentText : argumentName + ": " + currentText;
        var argument = SyntaxFactory.ParseArgumentList("(" + text + ")").Arguments[0]
            .WithLeadingTrivia(SyntaxFactory.Space);
        var newCreation = creation.WithArgumentList(argumentList.AddArguments(argument));
        return document.WithSyntaxRoot(root.ReplaceNode(creation, newCreation));
    }

    private static async Task<Document> ReplaceCreationAsync(
        Document document,
        BaseObjectCreationExpressionSyntax creation,
        string factoryText,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null)
        {
            return document;
        }

        var replacement = SyntaxFactory.ParseExpression(factoryText).WithTriviaFrom(creation);
        return document.WithSyntaxRoot(root.ReplaceNode(creation, replacement));
    }
}
