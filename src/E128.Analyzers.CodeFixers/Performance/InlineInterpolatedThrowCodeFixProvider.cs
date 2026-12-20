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

namespace E128.Analyzers.Performance;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(InlineInterpolatedThrowCodeFixProvider))]
[Shared]
public sealed class InlineInterpolatedThrowCodeFixProvider : E128CodeFixProviderBase
{
    private const int MaxHelperNameSuffix = 99;

    private const string AttributeSuffix = "Attribute";

    public override ImmutableArray<string> FixableDiagnosticIds => [InlineInterpolatedThrowAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        if (!TryGetTarget(
                root,
                diagnostic,
                out var throwStatement,
                out var typeDeclaration,
                out var function))
        {
            return;
        }

        var model = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (model is null
            || !TryBuildPlan(throwStatement, function, typeDeclaration, model, context.CancellationToken, out var plan))
        {
            return;
        }

        var resolved = plan;
        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Move the throw into a helper method",
            nameof(InlineInterpolatedThrowCodeFixProvider),
            _ => Task.FromResult(ApplyFix(context.Document, root, resolved)));
    }

    private static bool TryGetTarget(
        SyntaxNode root,
        Diagnostic diagnostic,
        [NotNullWhen(true)] out ThrowStatementSyntax? throwStatement,
        [NotNullWhen(true)] out TypeDeclarationSyntax? typeDeclaration,
        [NotNullWhen(true)] out SyntaxNode? function)
    {
        throwStatement = root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true) as ThrowStatementSyntax;
        typeDeclaration = null;
        function = null;
        if (throwStatement is null
            || throwStatement.Parent is not (BlockSyntax or SwitchSectionSyntax)
            || ContainsDirectives(throwStatement))
        {
            return false;
        }

        typeDeclaration = throwStatement.FirstAncestorOrSelf<TypeDeclarationSyntax>();
        if (typeDeclaration is null or InterfaceDeclarationSyntax)
        {
            return false;
        }

        function = InlineInterpolatedThrowAnalyzer.FindEnclosingFunction(throwStatement);
        return function is not null;
    }

    private static bool TryBuildPlan(
        ThrowStatementSyntax throwStatement,
        SyntaxNode function,
        TypeDeclarationSyntax typeDeclaration,
        SemanticModel model,
        CancellationToken cancellationToken,
        [NotNullWhen(true)] out Plan? plan)
    {
        plan = null;
        if (!TryGetThrownType(throwStatement, model, cancellationToken, out var thrownType)
            || throwStatement.Expression is not { } expression
            || !CanMoveExpression(expression, function, typeDeclaration, model, out var usesInstance, cancellationToken)
            || !TryPickName(typeDeclaration, thrownType.Name, out var helperName))
        {
            return false;
        }

        var doesNotReturnType = FrameworkTypes.ResolveUnique(model.Compilation, InlineInterpolatedThrowAnalyzer.DoesNotReturnMetadataName);
        if (doesNotReturnType is null
            || model.GetDeclaredSymbol(function, cancellationToken) is not IMethodSymbol functionSymbol
            || !TryGetReturnTypeName(function, functionSymbol, model, throwStatement.SpanStart, out var returnTypeName))
        {
            return false;
        }

        var attributeName = TrimAttributeSuffix(doesNotReturnType.ToMinimalDisplayString(model, throwStatement.SpanStart));
        var anchor = throwStatement.FirstAncestorOrSelf<MemberDeclarationSyntax>() ?? typeDeclaration;
        plan = new Plan(
            throwStatement,
            typeDeclaration,
            helperName,
            attributeName,
            returnTypeName,
            usesInstance,
            new Layout(FixSyntax.MemberIndentation(anchor), FixSyntax.LineBreak(anchor)));
        return true;
    }

    private static bool TryGetReturnTypeName(
        SyntaxNode function,
        IMethodSymbol symbol,
        SemanticModel model,
        int position,
        out string? returnTypeName)
    {
        returnTypeName = null;
        if (symbol.IsAsync || symbol.ReturnsByRef || symbol.ReturnsByRefReadonly || ContainsYield(function))
        {
            return false;
        }

        if (symbol.ReturnsVoid)
        {
            return true;
        }

        returnTypeName = symbol.ReturnType
            .WithNullableAnnotation(NullableAnnotation.NotAnnotated)
            .ToMinimalDisplayString(model, position);
        return true;
    }

    private static bool ContainsYield(SyntaxNode function)
    {
        foreach (var node in function.DescendantNodes(static node => node is not AnonymousFunctionExpressionSyntax
                                                                       and not LocalFunctionStatementSyntax))
        {
            if (node is YieldStatementSyntax)
            {
                return true;
            }
        }

        return false;
    }

    private static string TrimAttributeSuffix(string name)
    {
        return name.EndsWith(AttributeSuffix, System.StringComparison.Ordinal)
            ? name.Substring(0, name.Length - AttributeSuffix.Length)
            : name;
    }

    private static bool TryGetThrownType(
        ThrowStatementSyntax throwStatement,
        SemanticModel model,
        CancellationToken cancellationToken,
        [NotNullWhen(true)] out INamedTypeSymbol? thrownType)
    {
        thrownType = null;
        if (throwStatement.Expression is not BaseObjectCreationExpressionSyntax creation
            || model.GetTypeInfo(creation, cancellationToken).Type is not INamedTypeSymbol resolved)
        {
            return false;
        }

        thrownType = resolved;
        return true;
    }

    private static bool CanMoveExpression(
        ExpressionSyntax expression,
        SyntaxNode function,
        TypeDeclarationSyntax typeDeclaration,
        SemanticModel model,
        out bool usesInstance,
        CancellationToken cancellationToken)
    {
        usesInstance = false;
        foreach (var identifier in expression.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>())
        {
            var symbol = model.GetSymbolInfo(identifier, cancellationToken).Symbol;
            if (IsUnmovableSymbol(symbol))
            {
                return false;
            }

            if (IsInstanceMember(symbol) && ReferencesCurrentInstance(identifier))
            {
                usesInstance = true;
            }
        }

        if (expression.DescendantNodesAndSelf().Any(static node => node is ThisExpressionSyntax or BaseExpressionSyntax))
        {
            usesInstance = true;
        }

        return !(usesInstance && (IsStaticFunction(function) || typeDeclaration.Modifiers.Any(SyntaxKind.StaticKeyword)));
    }

    private static bool ReferencesCurrentInstance(IdentifierNameSyntax identifier)
    {
        return identifier.Parent is not MemberAccessExpressionSyntax access
               || !access.IsKind(SyntaxKind.SimpleMemberAccessExpression)
               || !ReferenceEquals(access.Name, identifier);
    }

    private static bool IsUnmovableSymbol(ISymbol? symbol)
    {
        return symbol is null or ILocalSymbol or IParameterSymbol or IRangeVariableSymbol or ITypeParameterSymbol;
    }

    private static bool IsInstanceMember(ISymbol? symbol)
    {
        return symbol switch
        {
            IFieldSymbol { IsStatic: false } => true,
            IPropertySymbol { IsStatic: false } => true,
            IMethodSymbol { IsStatic: false } => true,
            IEventSymbol { IsStatic: false } => true,
            _ => false
        };
    }

    private static bool IsStaticFunction(SyntaxNode function)
    {
        return function is MemberDeclarationSyntax member && member.Modifiers.Any(SyntaxKind.StaticKeyword);
    }

    private static bool TryPickName(TypeDeclarationSyntax typeDeclaration, string exceptionName, out string name)
    {
        var baseName = "Throw" + exceptionName;
        for (var suffix = 1; suffix <= MaxHelperNameSuffix; suffix++)
        {
            var candidate = suffix is 1
                ? baseName
                : baseName + suffix.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (!FixSyntax.HasMemberNamed(typeDeclaration, candidate, includeProperties: true, includeMethods: true))
            {
                name = candidate;
                return true;
            }
        }

        name = string.Empty;
        return false;
    }

    private static bool ContainsDirectives(ThrowStatementSyntax throwStatement)
    {
        foreach (var trivia in throwStatement.DescendantTrivia())
        {
            if (trivia.IsDirective)
            {
                return true;
            }
        }

        return false;
    }

    private static Document ApplyFix(Document document, SyntaxNode root, Plan plan)
    {
        var helper = BuildHelper(plan);
        if (helper is null)
        {
            return document;
        }

        var callStatement = plan.ReturnTypeName is null
            ? plan.HelperName + "();"
            : "return " + plan.HelperName + "();";
        var call = SyntaxFactory.ParseStatement(callStatement)
            .WithTriviaFrom(plan.ThrowStatement);
        var updatedType = plan.TypeDeclaration.ReplaceNode(plan.ThrowStatement, call);
        updatedType = updatedType.AddMembers(helper);

        return document.WithSyntaxRoot(root.ReplaceNode(plan.TypeDeclaration, updatedType));
    }

    private static MethodDeclarationSyntax? BuildHelper(Plan plan)
    {
        var modifiers = plan.UsesInstance ? "private " : "private static ";
        var returnType = plan.ReturnTypeName ?? "void";
        var bodyIndent = plan.Layout.Indent + "    ";
        var throwText = plan.ThrowStatement.WithoutLeadingTrivia().ToFullString().TrimEnd();
        var text = "[" + plan.AttributeName + "]" + plan.Layout.LineBreak
                   + plan.Layout.Indent + modifiers + returnType + " " + plan.HelperName + "()" + plan.Layout.LineBreak
                   + plan.Layout.Indent + "{" + plan.Layout.LineBreak
                   + bodyIndent + throwText + plan.Layout.LineBreak
                   + plan.Layout.Indent + "}";
        var member = SyntaxFactory.ParseMemberDeclaration(text) as MethodDeclarationSyntax;
        return member?
            .WithLeadingTrivia(SyntaxFactory.TriviaList(SyntaxFactory.LineFeed, SyntaxFactory.Whitespace(plan.Layout.Indent)))
            .WithTrailingTrivia(SyntaxFactory.EndOfLine(plan.Layout.LineBreak));
    }

    private sealed class Layout(string indent, string lineBreak)
    {
        internal string Indent { get; } = indent;

        internal string LineBreak { get; } = lineBreak;
    }

    private sealed class Plan(
        ThrowStatementSyntax throwStatement,
        TypeDeclarationSyntax typeDeclaration,
        string helperName,
        string attributeName,
        string? returnTypeName,
        bool usesInstance,
        Layout layout)
    {
        internal ThrowStatementSyntax ThrowStatement { get; } = throwStatement;

        internal TypeDeclarationSyntax TypeDeclaration { get; } = typeDeclaration;

        internal string HelperName { get; } = helperName;

        internal string AttributeName { get; } = attributeName;

        internal string? ReturnTypeName { get; } = returnTypeName;

        internal bool UsesInstance { get; } = usesInstance;

        internal Layout Layout { get; } = layout;
    }
}
