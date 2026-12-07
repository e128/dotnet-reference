using System;
using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Unsafe;

/// <summary>
///     E128200 code fix: rewrites a <c lang="csharp">delegate*</c> local as a <see cref="Func{T}" />
///     or <see cref="Action" /> delegate. The fix accepts only a local whose every reference is a
///     direct invocation in the declaring function, because that local never escapes to native code. A
///     local that reaches a method argument, a field, a return value, or a closure could cross a native
///     boundary, and a delegate at that boundary recreates the E128128 unrooted-delegate hazard. The fix
///     declines that shape. It also declines a signature that a delegate type cannot express: a pointer
///     type, a function pointer type, a ref struct, or more than 16 parameters.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(FunctionPointerTypeCodeFixProvider))]
[Shared]
public sealed class FunctionPointerTypeCodeFixProvider : E128CodeFixProviderBase
{
    private const string Title = "Replace the function pointer with a delegate";
    private const int MaxDelegateParameters = 16;

    /// <inheritdoc />
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [FunctionPointerTypeAnalyzer.DiagnosticId];

    /// <inheritdoc />
    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        if (FindLocal(root, diagnostic) is not { } target)
        {
            return;
        }

        var model = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (model is null
            || !AllTypesFitTypeArguments(target.Pointer, model, context.CancellationToken)
            || model.GetDeclaredSymbol(target.Declarator, context.CancellationToken) is not ILocalSymbol symbol
            || !OnlyInvokedInScope(target.Statement, symbol, model, context.CancellationToken))
        {
            return;
        }

        var returnsVoid = ReturnsVoid(target.Pointer);
        var visibleTypes = model.LookupNamespacesAndTypes(
            target.Statement.SpanStart,
            name: returnsVoid ? "Action" : "Func");
        if (visibleTypes.Any(static type => !IsSystemType(type)))
        {
            return;
        }

        var delegateType = DelegateType(target.Pointer, returnsVoid);
        var rewritten = target.Statement.ReplaceNodes(
            new SyntaxNode[] { target.Pointer, target.Address },
            (original, _) => ReferenceEquals(original, target.Pointer)
                ? delegateType.WithTriviaFrom(original)
                : target.Operand.WithTriviaFrom(original));

        var changedRoot = root.ReplaceNode(target.Statement, rewritten);
        var newRoot = visibleTypes.IsEmpty
            ? UsingDirectives.AddIfMissing(changedRoot, "System")
            : changedRoot;

        CodeFixRegistration.Register(
            context,
            diagnostic,
            Title,
            nameof(FunctionPointerTypeCodeFixProvider),
            _ => Task.FromResult(context.Document.WithSyntaxRoot(newRoot)));
    }

    private static (FunctionPointerTypeSyntax Pointer,
        VariableDeclaratorSyntax Declarator,
        PrefixUnaryExpressionSyntax Address,
        ExpressionSyntax Operand,
        LocalDeclarationStatementSyntax Statement)? FindLocal(SyntaxNode root, Diagnostic diagnostic)
    {
        if (root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true) is not FunctionPointerTypeSyntax pointer
            || !IsPlainSignature(pointer)
            || pointer.Parent is not VariableDeclarationSyntax { Variables.Count: 1 } declaration
            || declaration.Parent is not LocalDeclarationStatementSyntax statement
            || declaration.Variables[0].Initializer?.Value is not PrefixUnaryExpressionSyntax
            {
                RawKind: (int)SyntaxKind.AddressOfExpression,
                Operand: IdentifierNameSyntax or MemberAccessExpressionSyntax
            } address)
        {
            return null;
        }

        return (pointer, declaration.Variables[0], address, address.Operand, statement);
    }

    private static bool IsPlainSignature(FunctionPointerTypeSyntax pointer)
    {
        return pointer.CallingConvention is null
            && pointer.ParameterList.Parameters.Count <= MaxDelegateParameters + 1
            && pointer.ParameterList.Parameters.All(static parameter => parameter.Modifiers.Count is 0
                && parameter.Type is not (PointerTypeSyntax or FunctionPointerTypeSyntax));
    }

    private static bool AllTypesFitTypeArguments(
        FunctionPointerTypeSyntax pointer,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        foreach (var parameter in pointer.ParameterList.Parameters)
        {
            var type = model.GetTypeInfo(parameter.Type, cancellationToken).Type;
            if (type is { TypeKind: TypeKind.Pointer or TypeKind.FunctionPointer } or { IsRefLikeType: true })
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsSystemType(ISymbol symbol)
    {
        return symbol is INamedTypeSymbol { ContainingNamespace: { ContainingNamespace.IsGlobalNamespace: true } containing }
            && string.Equals(containing.Name, "System", StringComparison.Ordinal);
    }

    private static bool OnlyInvokedInScope(
        LocalDeclarationStatementSyntax statement,
        ILocalSymbol symbol,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        var member = statement.FirstAncestorOrSelf<MemberDeclarationSyntax>();
        var scope = member is null or GlobalStatementSyntax
            ? statement.AncestorsAndSelf().Last()
            : member;
        var declaringFunction = EnclosingFunction(statement);

        foreach (var node in scope.DescendantNodes())
        {
            if (node is IdentifierNameSyntax identifier
                && string.Equals(identifier.Identifier.ValueText, symbol.Name, StringComparison.Ordinal)
                && SymbolEqualityComparer.Default.Equals(
                    model.GetSymbolInfo(identifier, cancellationToken).Symbol,
                    symbol)
                && !(identifier.Parent is InvocationExpressionSyntax invocation
                     && ReferenceEquals(invocation.Expression, identifier)
                     && ReferenceEquals(EnclosingFunction(identifier), declaringFunction)))
            {
                return false;
            }
        }

        return true;
    }

    private static SyntaxNode? EnclosingFunction(SyntaxNode node)
    {
        return node.FirstAncestorOrSelf<SyntaxNode>(static ancestor =>
            ancestor is AnonymousFunctionExpressionSyntax
                or LocalFunctionStatementSyntax
                or (MemberDeclarationSyntax and not GlobalStatementSyntax));
    }

    private static bool ReturnsVoid(FunctionPointerTypeSyntax pointer)
    {
        return pointer.ParameterList.Parameters.Last().Type is PredefinedTypeSyntax
        {
            Keyword.RawKind: (int)SyntaxKind.VoidKeyword
        };
    }

    /// <summary>
    ///     Builds the delegate type from the pointer signature. The last type argument of a
    ///     <c lang="csharp">delegate*</c> is the return type, so a trailing <see langword="void" />
    ///     selects <see cref="Action" /> and every other return selects
    ///     <see cref="Func{T}" />. A zero-parameter void pointer becomes the bare
    ///     <see cref="Action" /> name, which takes no type arguments.
    /// </summary>
    private static TypeSyntax DelegateType(FunctionPointerTypeSyntax pointer, bool returnsVoid)
    {
        var parameters = pointer.ParameterList.Parameters;
        var typeArguments = parameters
            .Take(parameters.Count - 1)
            .Select(static parameter => parameter.Type.WithoutTrivia())
            .ToList();

        if (!returnsVoid)
        {
            typeArguments.Add(parameters.Last().Type.WithoutTrivia());
        }

        var name = returnsVoid ? "Action" : "Func";
        if (typeArguments.Count is 0)
        {
            return SyntaxFactory.IdentifierName(name);
        }

        return SyntaxFactory.GenericName(
            SyntaxFactory.Identifier(name),
            SyntaxFactory.TypeArgumentList(SyntaxFactory.SeparatedList(typeArguments)));
    }
}
