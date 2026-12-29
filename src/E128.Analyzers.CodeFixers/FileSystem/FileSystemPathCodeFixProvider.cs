using System;
using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.FileSystem;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(FileSystemPathCodeFixProvider))]
[Shared]
public sealed class FileSystemPathCodeFixProvider : E128CodeFixProviderBase
{
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [FileSystemPathAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        if (!diagnostic.Properties.TryGetValue(FileSystemPathAnalyzer.SuggestedTypeKey, out var suggested)
            || suggested is null)
        {
            return;
        }

        var node = root.FindNode(diagnostic.Location.SourceSpan);

        var isAmbiguous = string.Equals(suggested, FileSystemPathAnalyzer.SuggestedAmbiguous, StringComparison.Ordinal);
        if (node is ParameterSyntax && !isAmbiguous)
        {
            return;
        }

        if (await DeclinesAsync(context, node).ConfigureAwait(false))
        {
            return;
        }

        if (isAmbiguous)
        {
            RegisterFix(context, diagnostic, node, FileSystemPathAnalyzer.SuggestedFileInfo);
            RegisterFix(context, diagnostic, node, FileSystemPathAnalyzer.SuggestedDirectoryInfo);
        }
        else
        {
            RegisterFix(context, diagnostic, node, suggested);
        }
    }

    private static async Task<bool> DeclinesAsync(CodeFixContext context, SyntaxNode node)
    {
        return node switch
        {
            ParameterSyntax parameter => !await CanChangeParameterTypeAsync(context, parameter).ConfigureAwait(false),
            PredefinedTypeSyntax => node.FirstAncestorOrSelf<ObjectCreationExpressionSyntax>() is { } creation
                && DependsOnDeclaredTarget(creation),
            _ => false,
        };
    }

    private static async Task<bool> CanChangeParameterTypeAsync(CodeFixContext context, ParameterSyntax parameter)
    {
        if (parameter.Default is not null)
        {
            return false;
        }

        if (parameter.Parent?.Parent is MethodDeclarationSyntax method
            && (method.Modifiers.Any(SyntaxKind.OverrideKeyword) || method.ExplicitInterfaceSpecifier is not null))
        {
            return false;
        }

        if (parameter.Parent?.Parent is not MethodDeclarationSyntax declared)
        {
            return true;
        }

        var semanticModel = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        return semanticModel?.GetDeclaredSymbol(declared, context.CancellationToken) is not IMethodSymbol symbol
            || !InterfaceMembers.Implements(symbol);
    }

    private static bool DependsOnDeclaredTarget(ObjectCreationExpressionSyntax creation)
    {
        return creation.Parent switch
        {
            EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax { Type: IdentifierNameSyntax { IsVar: true } } } } => false,
            EqualsValueClauseSyntax or AssignmentExpressionSyntax or ReturnStatementSyntax or ArrowExpressionClauseSyntax => true,
            _ => false,
        };
    }

    private static void RegisterFix(
        CodeFixContext context,
        Diagnostic diagnostic,
        SyntaxNode node,
        string typeName)
    {
        if (node is not ParameterSyntax and not PredefinedTypeSyntax)
        {
            return;
        }

        var title = $"Change type to {typeName}";
        CodeFixRegistration.Register(context, diagnostic, title, $"{nameof(FileSystemPathCodeFixProvider)}_{typeName}", ct => ApplyFixAsync(context.Document, node, typeName, ct));
    }

    private static async Task<Document> ApplyFixAsync(
        Document document,
        SyntaxNode node,
        string typeName,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null)
        {
            return document;
        }

        var replacement = SyntaxFactory.IdentifierName(typeName);
        SyntaxNode newRoot;

        if (node is ParameterSyntax param && param.Type is not null)
        {
            var newParam = param.WithType(replacement.WithTriviaFrom(param.Type));
            newRoot = root.ReplaceNode(param, newParam);
        }
        else if (node is PredefinedTypeSyntax predefined)
        {
            newRoot = root.ReplaceNode(predefined, replacement.WithTriviaFrom(predefined));
        }
        else
        {
            return document;
        }

        newRoot = UsingDirectives.AddIfMissing(newRoot, "System.IO");
        return document.WithSyntaxRoot(newRoot);
    }
}
