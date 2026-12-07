using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.FindSymbols;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;

namespace E128.Analyzers.Performance;

/// <summary>
///     Code fix for E128217: adds the <c lang="csharp">in</c> modifier to a large readonly
///     struct parameter and to every call-site argument that can be passed by reference.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(LargeStructByValueCodeFixProvider))]
[Shared]
public sealed class LargeStructByValueCodeFixProvider : E128CodeFixProviderBase
{
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [LargeStructByValueAnalyzer.DiagnosticId];

    public override FixAllProvider? GetFixAllProvider()
    {
        return null;
    }

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var cancellationToken = context.CancellationToken;
        var diagnostic = context.Diagnostics[0];

        if (root.FindNode(diagnostic.Location.SourceSpan) is not ParameterSyntax parameter)
        {
            return;
        }

        if (parameter.Parent?.Parent is not MethodDeclarationSyntax method)
        {
            return;
        }

        var model = await context.Document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
        if (model is null)
        {
            return;
        }

        if (model.GetDeclaredSymbol(method, cancellationToken) is not IMethodSymbol methodSymbol
            || model.GetDeclaredSymbol(parameter, cancellationToken) is not IParameterSymbol parameterSymbol)
        {
            return;
        }

        if (!CanChangeSignature(method, methodSymbol, parameterSymbol, model, cancellationToken))
        {
            return;
        }

        var callSites = await CollectCallSitesAsync(
            context.Document.Project.Solution,
            methodSymbol,
            parameterSymbol,
            cancellationToken).ConfigureAwait(false);
        if (callSites is null)
        {
            return;
        }

        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Pass the parameter by 'in'",
            nameof(LargeStructByValueCodeFixProvider),
            ct => ApplyAsync(context.Document, root, parameter.Span, callSites.Value, ct));
    }

    private static bool CanChangeSignature(
        MethodDeclarationSyntax method,
        IMethodSymbol methodSymbol,
        IParameterSymbol parameterSymbol,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        if (methodSymbol.MethodKind is not MethodKind.Ordinary)
        {
            return false;
        }

        if (method.Body is null && method.ExpressionBody is null)
        {
            return false;
        }

        if (HasAnyModifier(
            method,
            SyntaxKind.PartialKeyword,
            SyntaxKind.VirtualKeyword,
            SyntaxKind.AbstractKeyword,
            SyntaxKind.OverrideKeyword,
            SyntaxKind.ExternKeyword,
            SyntaxKind.NewKeyword))
        {
            return false;
        }

        if (parameterSymbol.Type is not INamedTypeSymbol { IsReadOnly: true })
        {
            return false;
        }

        if (IsExternallyVisible(methodSymbol) || HasSiblingWithFixedSignature(methodSymbol, parameterSymbol))
        {
            return false;
        }

        return !HasUnsafeUse(method, parameterSymbol, model, cancellationToken);
    }

    private static bool IsExternallyVisible(IMethodSymbol method)
    {
        return IsPublicApi(method) || IsVisibleToFriendAssembly(method);
    }

    private static bool IsPublicApi(IMethodSymbol method)
    {
        if (method.DeclaredAccessibility is not (Accessibility.Public
            or Accessibility.Protected
            or Accessibility.ProtectedOrInternal))
        {
            return false;
        }

        for (var type = method.ContainingType; type is not null; type = type.ContainingType)
        {
            if (type.DeclaredAccessibility is not Accessibility.Public)
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsVisibleToFriendAssembly(IMethodSymbol method)
    {
        var reachesFriends = method.DeclaredAccessibility is Accessibility.Internal
            or Accessibility.ProtectedOrInternal
            or Accessibility.ProtectedAndInternal;

        return reachesFriends
            && method.ContainingAssembly.GetAttributes().Any(static attribute =>
                TypeSymbols.IsNamed(attribute.AttributeClass, "InternalsVisibleToAttribute", "System.Runtime.CompilerServices"));
    }

    private static bool HasSiblingWithFixedSignature(IMethodSymbol method, IParameterSymbol parameter)
    {
        foreach (var member in method.ContainingType.GetMembers(method.Name))
        {
            if (member is IMethodSymbol sibling
                && !SymbolEqualityComparer.Default.Equals(sibling, method)
                && CollidesAfterFix(sibling, method, parameter.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static bool CollidesAfterFix(IMethodSymbol sibling, IMethodSymbol method, int fixedOrdinal)
    {
        if (sibling.Parameters.Length != method.Parameters.Length
            || sibling.TypeParameters.Length != method.TypeParameters.Length)
        {
            return false;
        }

        for (var index = 0; index < method.Parameters.Length; index++)
        {
            var other = sibling.Parameters[index];
            var own = method.Parameters[index];
            var ownByReference = index == fixedOrdinal || own.RefKind is not RefKind.None;
            var otherByReference = other.RefKind is not RefKind.None;
            if (otherByReference != ownByReference
                || !string.Equals(
                    other.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                    own.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                    StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    private static bool HasAnyModifier(MethodDeclarationSyntax method, params SyntaxKind[] kinds)
    {
        return Array.Exists(kinds, kind => method.Modifiers.Any(modifier => modifier.IsKind(kind)));
    }

    private static bool HasUnsafeUse(
        MethodDeclarationSyntax method,
        IParameterSymbol parameter,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        foreach (var node in method.DescendantNodes())
        {
            if (node is not IdentifierNameSyntax identifier)
            {
                continue;
            }

            if (!IsParameter(identifier, parameter, model, cancellationToken))
            {
                continue;
            }

            if (IsCaptured(identifier, method) || IsWriteTarget(identifier))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsParameter(
        IdentifierNameSyntax identifier,
        IParameterSymbol parameter,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        return SymbolEqualityComparer.Default.Equals(
            model.GetSymbolInfo(identifier, cancellationToken).Symbol,
            parameter);
    }

    private static bool IsCaptured(SyntaxNode node, MethodDeclarationSyntax method)
    {
        for (var current = node.Parent; current is not null && current != method; current = current.Parent)
        {
            if (current is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax or QueryExpressionSyntax)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsWriteTarget(IdentifierNameSyntax identifier)
    {
        return IsWriteContext(ClimbToReceiver(identifier));
    }

    private static SyntaxNode ClimbToReceiver(SyntaxNode target)
    {
        while (true)
        {
            var parent = target.Parent;
            SyntaxNode? climbed = parent switch
            {
                MemberAccessExpressionSyntax access when access.Expression == target => access,
                ElementAccessExpressionSyntax element when element.Expression == target => element,
                ArgumentSyntax { Parent: TupleExpressionSyntax tuple } argument when argument.Expression == target => tuple,
                _ => null,
            };

            if (climbed is null)
            {
                return target;
            }

            target = climbed;
        }
    }

    private static bool IsWriteContext(SyntaxNode target)
    {
        return target.Parent switch
        {
            AssignmentExpressionSyntax assignment => assignment.Left == target,
            PrefixUnaryExpressionSyntax prefix => IsModifyingOperator(prefix.Kind()),
            PostfixUnaryExpressionSyntax postfix => IsModifyingOperator(postfix.Kind()),
            RefExpressionSyntax => true,
            ArgumentSyntax argument => IsRefOrOut(argument),
            _ => false,
        };
    }

    private static bool IsModifyingOperator(SyntaxKind kind)
    {
        return kind is SyntaxKind.PreIncrementExpression
            or SyntaxKind.PreDecrementExpression
            or SyntaxKind.PostIncrementExpression
            or SyntaxKind.PostDecrementExpression
            or SyntaxKind.AddressOfExpression;
    }

    private static bool IsRefOrOut(ArgumentSyntax argument)
    {
        return argument.RefKindKeyword.IsKind(SyntaxKind.RefKeyword)
            || argument.RefKindKeyword.IsKind(SyntaxKind.OutKeyword);
    }

    private static async Task<ImmutableArray<(DocumentId Document, TextSpan Span)>?> CollectCallSitesAsync(
        Solution solution,
        IMethodSymbol methodSymbol,
        IParameterSymbol parameterSymbol,
        CancellationToken cancellationToken)
    {
        var references = await SymbolFinder
            .FindReferencesAsync(methodSymbol, solution, cancellationToken)
            .ConfigureAwait(false);
        var builder = ImmutableArray.CreateBuilder<(DocumentId, TextSpan)>();

        foreach (var reference in references)
        {
            if (!await TryAddReferenceAsync(reference, methodSymbol, parameterSymbol, builder, cancellationToken)
                    .ConfigureAwait(false))
            {
                return null;
            }
        }

        return builder.ToImmutable();
    }

    private static async Task<bool> TryAddReferenceAsync(
        ReferencedSymbol reference,
        IMethodSymbol methodSymbol,
        IParameterSymbol parameterSymbol,
        ImmutableArray<(DocumentId, TextSpan)>.Builder builder,
        CancellationToken cancellationToken)
    {
        foreach (var location in reference.Locations)
        {
            if (location.IsImplicit || location.Document is not { } document)
            {
                return false;
            }

            if (!await TryAddCallSiteAsync(
                    document,
                    location.Location.SourceSpan,
                    methodSymbol,
                    parameterSymbol,
                    builder,
                    cancellationToken)
                .ConfigureAwait(false))
            {
                return false;
            }
        }

        return true;
    }

    private static async Task<bool> TryAddCallSiteAsync(
        Document document,
        TextSpan span,
        IMethodSymbol methodSymbol,
        IParameterSymbol parameterSymbol,
        ImmutableArray<(DocumentId, TextSpan)>.Builder builder,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        var model = await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
        if (root is null || model is null)
        {
            return false;
        }

        if (IsDocumentationComment(root, span))
        {
            return true;
        }

        var invocation = root.FindNode(span, getInnermostNodeForTie: true)
            .Ancestors()
            .OfType<InvocationExpressionSyntax>()
            .FirstOrDefault();
        if (invocation is null)
        {
            return false;
        }

        if (IsNameof(invocation))
        {
            return true;
        }

        if (!IsTargetInvocation(invocation, span, methodSymbol, model, cancellationToken, out var operation))
        {
            return false;
        }

        AddArgument(operation, parameterSymbol, document, builder);
        return true;
    }

    private static bool IsDocumentationComment(SyntaxNode root, TextSpan span)
    {
        var trivia = root.FindTrivia(span.Start);
        return trivia.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia)
            || trivia.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia);
    }

    private static bool IsNameof(InvocationExpressionSyntax invocation)
    {
        return invocation.Expression is IdentifierNameSyntax name
            && string.Equals(name.Identifier.ValueText, "nameof", StringComparison.Ordinal);
    }

    private static bool IsTargetInvocation(
        InvocationExpressionSyntax invocation,
        TextSpan span,
        IMethodSymbol methodSymbol,
        SemanticModel model,
        CancellationToken cancellationToken,
        [NotNullWhen(true)] out IInvocationOperation? operation)
    {
        operation = null;

        if (!invocation.Expression.Span.Contains(span))
        {
            return false;
        }

        if (model.GetOperation(invocation, cancellationToken) is not IInvocationOperation resolved)
        {
            return false;
        }

        operation = resolved;
        return SymbolEqualityComparer.Default.Equals(
            resolved.TargetMethod.OriginalDefinition,
            methodSymbol.OriginalDefinition);
    }

    private static void AddArgument(
        IInvocationOperation operation,
        IParameterSymbol parameterSymbol,
        Document document,
        ImmutableArray<(DocumentId, TextSpan)>.Builder builder)
    {
        foreach (var argument in operation.Arguments)
        {
            if (IsPassableArgument(argument, parameterSymbol, out var syntax))
            {
                builder.Add((document.Id, syntax.Span));
                return;
            }
        }
    }

    private static bool IsPassableArgument(
        IArgumentOperation argument,
        IParameterSymbol parameterSymbol,
        [NotNullWhen(true)] out ArgumentSyntax? syntax)
    {
        syntax = null;

        if (!SymbolEqualityComparer.Default.Equals(argument.Parameter?.OriginalDefinition, parameterSymbol))
        {
            return false;
        }

        if (argument.Syntax is not ArgumentSyntax resolved
            || !resolved.RefKindKeyword.IsKind(SyntaxKind.None))
        {
            return false;
        }

        syntax = resolved;
        return CanBePassedByReference(argument.Value);
    }

    private static bool CanBePassedByReference(IOperation operation)
    {
        while (operation is IConversionOperation conversion)
        {
            if (!conversion.IsImplicit || !conversion.Conversion.IsIdentity)
            {
                return false;
            }

            operation = conversion.Operand;
        }

        return operation switch
        {
            ILocalReferenceOperation local => !local.Local.IsConst,
            IParameterReferenceOperation parameter => !IsQueryRangeVariable(parameter.Parameter),
            IFieldReferenceOperation field => IsFieldVariable(field),
            IArrayElementReferenceOperation => true,
            IInstanceReferenceOperation instance => IsValueTypeInstance(instance),
            _ => false,
        };
    }

    private static bool IsFieldVariable(IFieldReferenceOperation field)
    {
        if (field.Field.IsConst)
        {
            return false;
        }

        return field.Instance is null
            || field.Instance.Type is { IsReferenceType: true }
            || CanBePassedByReference(field.Instance);
    }

    private static bool IsValueTypeInstance(IInstanceReferenceOperation instance)
    {
        return instance.ReferenceKind is InstanceReferenceKind.ContainingTypeInstance
            && instance.Type is { IsValueType: true };
    }

    private static bool IsQueryRangeVariable(IParameterSymbol parameter)
    {
        return parameter.ContainingSymbol is IMethodSymbol
        {
            MethodKind: MethodKind.AnonymousFunction,
            IsImplicitlyDeclared: true
        };
    }

    private static async Task<Solution> ApplyAsync(
        Document declarationDocument,
        SyntaxNode declarationRoot,
        TextSpan parameterSpan,
        ImmutableArray<(DocumentId Document, TextSpan Span)> callSites,
        CancellationToken cancellationToken)
    {
        var spansByDocument = new Dictionary<DocumentId, List<TextSpan>> { [declarationDocument.Id] = [parameterSpan] };

        foreach (var (document, span) in callSites)
        {
            if (!spansByDocument.TryGetValue(document, out var spans))
            {
                spans = [];
                spansByDocument.Add(document, spans);
            }

            spans.Add(span);
        }

        var original = declarationDocument.Project.Solution;
        var solution = original;
        foreach (var entry in spansByDocument)
        {
            var documentId = entry.Key;
            var spans = entry.Value;
            var document = solution.GetDocument(documentId);
            if (document is null)
            {
                return original;
            }

            var root = documentId.Equals(declarationDocument.Id)
                ? declarationRoot
                : await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
            if (root is null || FindTargets(root, spans) is not { } targets)
            {
                return original;
            }

            solution = solution.WithDocumentSyntaxRoot(
                documentId,
                root.ReplaceNodes(targets, static (_, rewritten) => AddIn(rewritten)));
        }

        return solution;
    }

    private static List<SyntaxNode>? FindTargets(SyntaxNode root, List<TextSpan> spans)
    {
        var targets = new List<SyntaxNode>();
        foreach (var span in spans.Distinct())
        {
            if (!root.FullSpan.Contains(span))
            {
                return null;
            }

            if (FindTarget(root, span) is not { } target)
            {
                return null;
            }

            targets.Add(target);
        }

        return targets;
    }

    private static SyntaxNode? FindTarget(SyntaxNode root, TextSpan span)
    {
        foreach (var node in root.FindNode(span).AncestorsAndSelf())
        {
            if (node.Span == span && node is ArgumentSyntax or ParameterSyntax)
            {
                return node;
            }
        }

        return null;
    }

    private static SyntaxNode AddIn(SyntaxNode rewritten)
    {
        return rewritten switch
        {
            ParameterSyntax parameter => AddInModifier(parameter),
            ArgumentSyntax argument => AddInKeyword(argument),
            _ => rewritten,
        };
    }

    private static ParameterSyntax AddInModifier(ParameterSyntax parameter)
    {
        var modifiers = InModifierHelper.AddModifier(parameter.Modifiers, SyntaxKind.InKeyword);
        if (parameter.Modifiers.Count is not 0 || parameter.Type is not { } type)
        {
            return parameter.WithModifiers(modifiers);
        }

        var inToken = SyntaxFactory.Token(
            type.GetLeadingTrivia(),
            SyntaxKind.InKeyword,
            SyntaxFactory.TriviaList(SyntaxFactory.Space));

        return parameter
            .WithModifiers(modifiers.Replace(modifiers[0], inToken))
            .WithType(type.WithLeadingTrivia(default(SyntaxTriviaList)));
    }

    private static ArgumentSyntax AddInKeyword(ArgumentSyntax argument)
    {
        var space = SyntaxFactory.TriviaList(SyntaxFactory.Space);
        if (argument.NameColon is not null)
        {
            return argument.WithRefKindKeyword(
                SyntaxFactory.Token(default, SyntaxKind.InKeyword, space));
        }

        var inToken = SyntaxFactory.Token(argument.GetLeadingTrivia(), SyntaxKind.InKeyword, space);
        return argument
            .WithLeadingTrivia(default(SyntaxTriviaList))
            .WithRefKindKeyword(inToken);
    }
}
