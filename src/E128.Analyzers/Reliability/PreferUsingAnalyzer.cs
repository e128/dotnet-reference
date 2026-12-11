using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using E128.Analyzers.Testing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128358: Flags a Dispose call on a created local that a using scope could own.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed partial class PreferUsingAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128358";

    private static readonly ImmutableHashSet<string> FileFactoryNames = ImmutableHashSet.Create(
        StringComparer.Ordinal, "Open", "OpenRead", "OpenWrite", "OpenText", "Create", "CreateText", "AppendText");

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Prefer a using scope",
        "Declare the local with a using statement or declaration so it is disposed when an exception escapes",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "A using statement or declaration disposes a local on every exit from its scope. An explicit Dispose call runs only when control reaches it.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static start =>
        {
            if (XunitTestHelper.IsTestCompilation(start.Compilation, start.CancellationToken))
            {
                return;
            }

            var disposable = start.Compilation.GetTypeByMetadataName("System.IDisposable");
            if (disposable is null)
            {
                return;
            }

            var file = start.Compilation.GetTypeByMetadataName("System.IO.File");
            start.RegisterSyntaxNodeAction(
                nodeContext => Analyze(nodeContext, disposable, file),
                SyntaxKind.ExpressionStatement);
        });
    }

    private static void Analyze(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol disposable,
        INamedTypeSymbol? file)
    {
        if (Locate(context) is not { } usage
            || !DisposableTypes.IsDisposable(usage.Local.Type, disposable, null)
            || IsCaptured(usage, context)
            || !IsReported(usage, context, disposable, file))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, usage.Dispose.Expression.GetLocation()));
    }

    private static Usage? Locate(SyntaxNodeAnalysisContext context)
    {
        var statement = (ExpressionStatementSyntax)context.Node;
        if (DisposedLocal(statement, context) is not { } local
            || !TryDeclared(local, context, out var declaration, out var initializer)
            || declaration is null
            || initializer is null
            || statement.Parent is not BlockSyntax disposeBlock
            || declaration.Parent is not BlockSyntax declarationBlock)
        {
            return null;
        }

        var sameBlock = disposeBlock.SyntaxTree == declarationBlock.SyntaxTree
                        && disposeBlock.Span == declarationBlock.Span;
        return new Usage(
            statement, local, initializer, declaration, disposeBlock, declarationBlock, sameBlock);
    }

    private static ILocalSymbol? DisposedLocal(
        ExpressionStatementSyntax statement,
        SyntaxNodeAnalysisContext context)
    {
        var expression = statement.Expression is ConditionalAccessExpressionSyntax
        {
            WhenNotNull: InvocationExpressionSyntax guarded,
        }
            ? guarded
            : statement.Expression;
        if (expression is not InvocationExpressionSyntax { ArgumentList.Arguments.Count: 0 } invocation
            || Receiver(invocation) is not { } receiver
            || context.SemanticModel.GetSymbolInfo(receiver, context.CancellationToken).Symbol
            is not ILocalSymbol { IsRef: false } local
            || local.Type.IsValueType)
        {
            return null;
        }

        return local;
    }

    private static bool TryDeclared(
        ILocalSymbol local,
        SyntaxNodeAnalysisContext context,
        out LocalDeclarationStatementSyntax? declaration,
        out ExpressionSyntax? initializer)
    {
        declaration = null;
        initializer = null;
        if (local.DeclaringSyntaxReferences.Length is not 1
            || local.DeclaringSyntaxReferences[0].GetSyntax(context.CancellationToken)
            is not VariableDeclaratorSyntax { Initializer.Value: { } value } declarator
            || declarator.Parent?.Parent is not LocalDeclarationStatementSyntax found
            || found.UsingKeyword.IsKind(SyntaxKind.UsingKeyword))
        {
            return false;
        }

        declaration = found;
        initializer = value;
        return true;
    }

    private static bool IsCaptured(Usage usage, SyntaxNodeAnalysisContext context)
    {
        var scope = usage.Dispose.AncestorsAndSelf().FirstOrDefault(static node =>
            node is AnonymousFunctionExpressionSyntax
                or LocalFunctionStatementSyntax
                or BaseMethodDeclarationSyntax
                or AccessorDeclarationSyntax) ?? usage.Dispose.SyntaxTree.GetRoot(context.CancellationToken);

        return References(scope, usage.Local, context).Any(reference => reference.Ancestors()
            .TakeWhile(ancestor => ancestor != scope)
            .Any(static ancestor =>
                ancestor is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax));
    }

    private static bool IsReported(
        Usage usage,
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol disposable,
        INamedTypeSymbol? file)
    {
        return usage.SameBlock
            ? IsSameBlockUsage(usage, context, disposable, file)
            : IsFinallyUsage(usage, context, disposable, file);
    }

    private static bool IsSameBlockUsage(
        Usage usage,
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol disposable,
        INamedTypeSymbol? file)
    {
        return usage.DeclaredStatement.SpanStart < usage.Dispose.SpanStart
               && IsCreation(usage.InitialValue, context, disposable, file)
               && OnlyBorrowedBetween(
                   usage.DeclarationBlock,
                   usage.DeclaredStatement.SpanStart,
                   usage.Dispose.SpanStart,
                   usage.Local,
                   context)
               && !UsedAfter(usage.DeclarationBlock, usage.Dispose.SpanStart, usage.Local, context);
    }

    private static bool IsFinallyUsage(
        Usage usage,
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol disposable,
        INamedTypeSymbol? file)
    {
        if (EnclosingTry(usage) is not { } statement
            || usage.DeclaredStatement.SpanStart >= statement.SpanStart
            || !OnlyBorrowedBetween(
                usage.DeclarationBlock,
                usage.DeclaredStatement.SpanStart,
                statement.SpanStart,
                usage.Local,
                context)
            || UsedAfter(usage.DeclarationBlock, statement.SpanStart, usage.Local, context))
        {
            return false;
        }

        return IsCreation(usage.InitialValue, context, disposable, file)
               && AllBorrowed(statement.Block, usage.Local, context);
    }

    private static TryStatementSyntax? EnclosingTry(Usage usage)
    {
        if (usage.DisposeBlock.Parent is not FinallyClauseSyntax
            {
                Parent: TryStatementSyntax { Catches.Count: 0 } statement,
            }
            || statement.Parent is not BlockSyntax block
            || block.SyntaxTree != usage.DeclarationBlock.SyntaxTree
            || block.Span != usage.DeclarationBlock.Span
            || usage.DisposeBlock.Statements.Count is not 1)
        {
            return null;
        }

        return statement;
    }

    private static bool OnlyBorrowedBetween(
        BlockSyntax block,
        int start,
        int end,
        ILocalSymbol local,
        SyntaxNodeAnalysisContext context)
    {
        foreach (var item in block.Statements)
        {
            if (item.SpanStart <= start || item.Span.End >= end)
            {
                continue;
            }

            if (HasNonBorrow(item, local, context))
            {
                return false;
            }
        }

        return true;
    }

    private static bool HasNonBorrow(
        SyntaxNode root,
        ILocalSymbol local,
        SyntaxNodeAnalysisContext context)
    {
        foreach (var identifier in References(root, local, context))
        {
            if (!IsBorrow(identifier))
            {
                return true;
            }
        }

        return false;
    }

    private static bool AllBorrowed(
        BlockSyntax block,
        ILocalSymbol local,
        SyntaxNodeAnalysisContext context)
    {
        foreach (var item in block.Statements)
        {
            if (HasNonBorrow(item, local, context))
            {
                return false;
            }
        }

        return true;
    }

    private static bool UsedAfter(
        BlockSyntax block,
        int position,
        ILocalSymbol local,
        SyntaxNodeAnalysisContext context)
    {
        foreach (var item in block.Statements)
        {
            if (item.SpanStart > position && HasReference(item, local, context))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsBorrow(IdentifierNameSyntax identifier)
    {
        var current = (ExpressionSyntax)identifier;
        while (current.Parent is ParenthesizedExpressionSyntax or CastExpressionSyntax)
        {
            current = (ExpressionSyntax)current.Parent;
        }

        return current.Parent switch
        {
            MemberAccessExpressionSyntax member when member.Expression == current =>
                member.Parent is not AssignmentExpressionSyntax assignment || assignment.Left != member,
            ArgumentSyntax argument => argument.RefKindKeyword.IsKind(SyntaxKind.None),
            _ => false,
        };
    }

    private static ExpressionSyntax? Receiver(InvocationExpressionSyntax invocation)
    {
        return invocation.Expression switch
        {
            MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Dispose" } member =>
                ExpressionUnwrapper.ParenthesesAndCasts(member.Expression),
            MemberBindingExpressionSyntax { Name.Identifier.ValueText: "Dispose" }
                when invocation.Parent is ConditionalAccessExpressionSyntax access =>
                ExpressionUnwrapper.ParenthesesAndCasts(access.Expression),
            _ => null,
        };
    }

    private static bool IsCreation(
        ExpressionSyntax expression,
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol disposable,
        INamedTypeSymbol? file)
    {
        var current = ExpressionUnwrapper.ParenthesesAndCasts(expression);
        if (current is BaseObjectCreationExpressionSyntax)
        {
            return context.SemanticModel.GetTypeInfo(current, context.CancellationToken).Type
                   is { } type && DisposableTypes.IsDisposable(type, disposable, null);
        }

        return current is InvocationExpressionSyntax invocation
               && context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol
               is IMethodSymbol method
               && IsFileFactory(method, file)
               && DisposableTypes.IsDisposable(method.ReturnType, disposable, null);
    }

    private static bool IsFileFactory(IMethodSymbol method, INamedTypeSymbol? file)
    {
        return file is not null
               && SymbolEqualityComparer.Default.Equals(method.ContainingType, file)
               && FileFactoryNames.Contains(method.Name);
    }

    private static bool HasReference(
        SyntaxNode root,
        ILocalSymbol local,
        SyntaxNodeAnalysisContext context)
    {
        foreach (var identifier in root.DescendantNodes().OfType<IdentifierNameSyntax>())
        {
            if (SymbolEqualityComparer.Default.Equals(
                context.SemanticModel.GetSymbolInfo(identifier, context.CancellationToken).Symbol,
                local))
            {
                return true;
            }
        }

        return false;
    }

    private static IEnumerable<IdentifierNameSyntax> References(
        SyntaxNode root,
        ILocalSymbol local,
        SyntaxNodeAnalysisContext context)
    {
        return root.DescendantNodes()
            .OfType<IdentifierNameSyntax>()
            .Where(identifier => SymbolEqualityComparer.Default.Equals(
                context.SemanticModel.GetSymbolInfo(identifier, context.CancellationToken).Symbol,
                local));
    }
}
