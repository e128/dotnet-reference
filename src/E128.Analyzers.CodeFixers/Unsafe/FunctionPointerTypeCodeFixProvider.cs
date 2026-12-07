using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Unsafe;

/// <summary>
///     E128200 code fix: rewrites a <c lang="csharp">delegate*</c> local as a <see cref="System.Func{T}" />
///     or <see cref="System.Action" /> delegate. The fix accepts only a local whose every reference is a
///     direct invocation, because that local never escapes to native code. A local that reaches a method
///     argument, a field, or a return value could cross a native boundary, and a delegate at that boundary
///     recreates the E128128 unrooted-delegate hazard. The fix declines that shape.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(FunctionPointerTypeCodeFixProvider))]
[Shared]
public sealed class FunctionPointerTypeCodeFixProvider : E128CodeFixProviderBase
{
    private const string Title = "Replace the function pointer with a delegate";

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
            || model.GetDeclaredSymbol(target.Declarator, context.CancellationToken) is not ILocalSymbol symbol
            || !OnlyInvokedInScope(target.Statement, symbol, model, context.CancellationToken)
            || DelegateType(target.Pointer) is not { } delegateType)
        {
            return;
        }

        var rewritten = target.Statement.ReplaceNodes(
            new SyntaxNode[] { target.Pointer, target.Address },
            (original, _) => ReferenceEquals(original, target.Pointer) ? delegateType : target.Operand);

        var newRoot = UsingDirectives.AddIfMissing(
            root.ReplaceNode(target.Statement, rewritten),
            "System");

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
            || pointer.CallingConvention is not null
            || !AllParametersAreManaged(pointer)
            || pointer.Parent is not VariableDeclarationSyntax { Variables.Count: 1 } declaration
            || declaration.Parent is not LocalDeclarationStatementSyntax statement)
        {
            return null;
        }

        var declarator = declaration.Variables[0];
        if (declarator.Initializer?.Value is not PrefixUnaryExpressionSyntax
            {
                RawKind: (int)SyntaxKind.AddressOfExpression
            } address
            || address.Operand is not (IdentifierNameSyntax or MemberAccessExpressionSyntax))
        {
            return null;
        }

        return (pointer, declarator, address, address.Operand, statement);
    }

    private static bool AllParametersAreManaged(FunctionPointerTypeSyntax pointer)
    {
        foreach (var parameter in pointer.ParameterList.Parameters)
        {
            if (parameter.Modifiers.Count is not 0)
            {
                return false;
            }
        }

        return true;
    }

    private static bool OnlyInvokedInScope(
        LocalDeclarationStatementSyntax statement,
        ILocalSymbol symbol,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        var scope = statement.FirstAncestorOrSelf<MemberDeclarationSyntax>();
        if (scope is null)
        {
            return false;
        }

        foreach (var node in scope.DescendantNodes())
        {
            if (node is IdentifierNameSyntax identifier
                && SymbolEqualityComparer.Default.Equals(
                    model.GetSymbolInfo(identifier, cancellationToken).Symbol,
                    symbol)
                && !IsDirectInvocation(identifier))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsDirectInvocation(IdentifierNameSyntax identifier)
    {
        return identifier.Parent is InvocationExpressionSyntax invocation
               && ReferenceEquals(invocation.Expression, identifier);
    }

    /// <summary>
    ///     Builds the delegate type from the pointer signature. The last type argument of a
    ///     <c lang="csharp">delegate*</c> is the return type, so a trailing <see langword="void" />
    ///     selects <see cref="System.Action" /> and every other return selects
    ///     <see cref="System.Func{T}" />. A zero-parameter void pointer becomes the bare
    ///     <see cref="System.Action" /> name, which takes no type arguments.
    /// </summary>
    private static TypeSyntax? DelegateType(FunctionPointerTypeSyntax pointer)
    {
        var parameters = pointer.ParameterList.Parameters;
        if (parameters.Count is 0)
        {
            return null;
        }

        var returnType = parameters.Last().Type;
        var isVoid = returnType is PredefinedTypeSyntax { Keyword.RawKind: (int)SyntaxKind.VoidKeyword };

        var argumentTypes = ImmutableArray.CreateBuilder<TypeSyntax>();
        for (var index = 0; index < parameters.Count - 1; index++)
        {
            argumentTypes.Add(parameters[index].Type.WithoutTrivia());
        }

        if (!isVoid)
        {
            argumentTypes.Add(returnType.WithoutTrivia());
        }

        var name = isVoid ? "Action" : "Func";
        if (argumentTypes.Count is 0)
        {
            return SyntaxFactory.IdentifierName(name);
        }

        return SyntaxFactory.GenericName(SyntaxFactory.Identifier(name))
            .WithTypeArgumentList(
                SyntaxFactory.TypeArgumentList(
                    SyntaxFactory.SeparatedList(argumentTypes)));
    }
}
