using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Security;

/// <summary>
///     Code fix for E128281: adds <c lang="csharp">[Authorize]</c> or <c lang="csharp">[AllowAnonymous]</c> to a
///     controller action, or appends <c lang="csharp">RequireAuthorization()</c> or
///     <c lang="csharp">AllowAnonymous()</c> to an endpoint chain.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(MissingEndpointAuthorizationCodeFixProvider))]
[Shared]
public sealed class MissingEndpointAuthorizationCodeFixProvider : E128CodeFixProviderBase
{
    private const string AuthorizationNamespace = "Microsoft.AspNetCore.Authorization";

    private const string BuilderNamespace = "Microsoft.AspNetCore.Builder";

    private const string AuthorizeAttributeName = "Authorize";

    private const string AllowAnonymousAttributeName = "AllowAnonymous";

    private const string RequireAuthorizationMethodName = "RequireAuthorization";

    private const string AllowAnonymousMethodName = "AllowAnonymous";

    public override ImmutableArray<string> FixableDiagnosticIds =>
        [MissingEndpointAuthorizationAnalyzer.DiagnosticId];

    protected override Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        var node = root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true);

        if (node.AncestorsAndSelf().OfType<MethodDeclarationSyntax>().FirstOrDefault() is { } method
            && method.Identifier.Span == diagnostic.Location.SourceSpan)
        {
            RegisterControllerFixes(context, root, diagnostic, method);
        }
        else if (node.AncestorsAndSelf().OfType<InvocationExpressionSyntax>().FirstOrDefault() is { } invocation)
        {
            RegisterEndpointFixes(context, root, diagnostic, invocation);
        }

        return Task.CompletedTask;
    }

    private static void RegisterControllerFixes(
        CodeFixContext context,
        SyntaxNode root,
        Diagnostic diagnostic,
        MethodDeclarationSyntax method)
    {
        var withActionAuthorize = AddMethodAttribute(method, AuthorizeAttributeName);
        var actionRoot = UsingDirectives.AddIfMissing(root.ReplaceNode(method, withActionAuthorize), AuthorizationNamespace);

        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Add [Authorize] to this action",
            "AddAuthorizeToAction",
            _ => Task.FromResult(context.Document.WithSyntaxRoot(actionRoot)));

        if (method.Parent is TypeDeclarationSyntax type)
        {
            var withTypeAuthorize = AddTypeAttribute(type, AuthorizeAttributeName);
            var typeRoot = UsingDirectives.AddIfMissing(root.ReplaceNode(type, withTypeAuthorize), AuthorizationNamespace);

            CodeFixRegistration.Register(
                context,
                diagnostic,
                "Add [Authorize] to the controller",
                "AddAuthorizeToController",
                _ => Task.FromResult(context.Document.WithSyntaxRoot(typeRoot)));
        }

        var withAllowAnonymous = AddMethodAttribute(method, AllowAnonymousAttributeName);
        var allowRoot = UsingDirectives.AddIfMissing(
            root.ReplaceNode(method, withAllowAnonymous),
            AuthorizationNamespace);

        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Add [AllowAnonymous]",
            "AddAllowAnonymous",
            _ => Task.FromResult(context.Document.WithSyntaxRoot(allowRoot)));
    }

    private static void RegisterEndpointFixes(
        CodeFixContext context,
        SyntaxNode root,
        Diagnostic diagnostic,
        InvocationExpressionSyntax invocation)
    {
        var top = TopOfChain(invocation);
        if (top.Parent is ArgumentSyntax or EqualsValueClauseSyntax or ReturnStatementSyntax)
        {
            return;
        }

        foreach (var (methodName, title, equivalenceKey) in new[]
                 {
                     (RequireAuthorizationMethodName, "Add .RequireAuthorization()", "AddRequireAuthorization"),
                     (AllowAnonymousMethodName, "Add .AllowAnonymous()", "AddAllowAnonymous")
                 })
        {
            var fixedTop = AppendCall(top, methodName);
            var newRoot = UsingDirectives.AddIfMissing(root.ReplaceNode(top, fixedTop), BuilderNamespace);

            CodeFixRegistration.Register(
                context,
                diagnostic,
                title,
                equivalenceKey,
                _ => Task.FromResult(context.Document.WithSyntaxRoot(newRoot)));
        }
    }

    private static InvocationExpressionSyntax AppendCall(ExpressionSyntax receiver, string methodName)
    {
        return SyntaxFactory.InvocationExpression(
            SyntaxFactory.MemberAccessExpression(
                SyntaxKind.SimpleMemberAccessExpression,
                receiver,
                SyntaxFactory.IdentifierName(methodName)));
    }

    private static ExpressionSyntax TopOfChain(ExpressionSyntax expression)
    {
        var current = expression;

        while (current.Parent is MemberAccessExpressionSyntax member
               && member.Expression == current
               && member.Parent is InvocationExpressionSyntax call)
        {
            current = call;
        }

        return current;
    }

    private static MethodDeclarationSyntax AddMethodAttribute(MethodDeclarationSyntax method, string attributeName)
    {
        var attribute = AttributeList(attributeName)
            .WithLeadingTrivia(method.GetLeadingTrivia())
            .WithTrailingTrivia(
                SyntaxFactory.LineFeed,
                SyntaxFactory.Whitespace(FixSyntax.MemberIndentation(method)));

        if (method.AttributeLists.Count is 0)
        {
            return method
                .WithLeadingTrivia(SyntaxFactory.TriviaList())
                .WithAttributeLists(SyntaxFactory.SingletonList(attribute));
        }

        var first = method.AttributeLists[0].WithLeadingTrivia(SyntaxFactory.TriviaList());
        return method.WithAttributeLists(
            method.AttributeLists.Replace(method.AttributeLists[0], first).Insert(0, attribute));
    }

    private static TypeDeclarationSyntax AddTypeAttribute(TypeDeclarationSyntax type, string attributeName)
    {
        var attribute = AttributeList(attributeName)
            .WithLeadingTrivia(type.GetLeadingTrivia())
            .WithTrailingTrivia(
                SyntaxFactory.LineFeed,
                SyntaxFactory.Whitespace(FixSyntax.MemberIndentation(type)));

        if (type.AttributeLists.Count is 0)
        {
            return type
                .WithLeadingTrivia(SyntaxFactory.TriviaList())
                .WithAttributeLists(SyntaxFactory.SingletonList(attribute));
        }

        var first = type.AttributeLists[0].WithLeadingTrivia(SyntaxFactory.TriviaList());
        return type.WithAttributeLists(
            type.AttributeLists.Replace(type.AttributeLists[0], first).Insert(0, attribute));
    }

    private static AttributeListSyntax AttributeList(string attributeName)
    {
        return SyntaxFactory.AttributeList(
            SyntaxFactory.SingletonSeparatedList(
                SyntaxFactory.Attribute(SyntaxFactory.IdentifierName(attributeName))));
    }
}
