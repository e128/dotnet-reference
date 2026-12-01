using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128260: A <c lang="csharp">Memory&lt;T&gt;</c> local is read after the owner that
///     produced it leaves a <c lang="csharp">using</c> statement. The owner returns its
///     buffer on dispose, so the retained slice reads memory that another caller can reuse.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class RetainedMemoryAfterDisposeAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128260";

    private const string MemoryOwnerMetadataName = "System.Buffers.IMemoryOwner`1";

    private const string MemoryManagerMetadataName = "System.Buffers.MemoryManager`1";

    private const string MemoryPropertyName = "Memory";

    private const string SliceMethodName = "Slice";

    private const string ToArrayMethodName = "ToArray";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Retained memory is read after its owner is disposed",
        "'{0}' is read after its owner is disposed: copy the data or finish the read inside the using scope",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "A memory owner returns its buffer on dispose. A Memory<T> slice that outlives the owner can read memory another caller has reused. Copy the data or finish the read inside the using scope.");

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
            var memoryOwner = start.Compilation.GetTypeByMetadataName(MemoryOwnerMetadataName);
            var memoryManager = start.Compilation.GetTypeByMetadataName(MemoryManagerMetadataName);

            if (memoryOwner is null && memoryManager is null)
            {
                return;
            }

            start.RegisterSyntaxNodeAction(
                node => Analyze(node, memoryOwner, memoryManager),
                SyntaxKind.UsingStatement);
        });
    }

    private static void Analyze(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol? memoryOwner,
        INamedTypeSymbol? memoryManager)
    {
        if (context.Node is not UsingStatementSyntax usingStatement
            || usingStatement.Parent is not BlockSyntax block
            || usingStatement.Statement is not { } body
            || ResolveOwner(usingStatement, context, memoryOwner, memoryManager) is not { } owner)
        {
            return;
        }

        var retained = FindRetainedLocals(body, block, owner, context);

        if (retained.Count is 0)
        {
            return;
        }

        ReportFirstUse(block, usingStatement, retained, context);
    }

    private static ISymbol? ResolveOwner(
        UsingStatementSyntax usingStatement,
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol? memoryOwner,
        INamedTypeSymbol? memoryManager)
    {
        return usingStatement.Declaration is not null
            ? ResolveDeclarationOwner(usingStatement.Declaration, context, memoryOwner, memoryManager)
            : ResolveExpressionOwner(usingStatement.Expression, context, memoryOwner, memoryManager);
    }

    private static ISymbol? ResolveDeclarationOwner(
        VariableDeclarationSyntax declaration,
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol? memoryOwner,
        INamedTypeSymbol? memoryManager)
    {
        if (declaration.Variables.Count is not 1)
        {
            return null;
        }

        var variable = declaration.Variables[0];

        return variable.Initializer is { } initializer
               && IsOwner(
                   context.SemanticModel.GetTypeInfo(initializer.Value, context.CancellationToken).Type,
                   memoryOwner,
                   memoryManager)
            ? context.SemanticModel.GetDeclaredSymbol(variable, context.CancellationToken)
            : null;
    }

    private static ISymbol? ResolveExpressionOwner(
        ExpressionSyntax? expression,
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol? memoryOwner,
        INamedTypeSymbol? memoryManager)
    {
        return expression is not null
               && IsOwner(
                   context.SemanticModel.GetTypeInfo(expression, context.CancellationToken).Type,
                   memoryOwner,
                   memoryManager)
            ? context.SemanticModel.GetSymbolInfo(expression, context.CancellationToken).Symbol
            : null;
    }

    private static HashSet<ILocalSymbol> FindRetainedLocals(
        StatementSyntax body,
        BlockSyntax block,
        ISymbol owner,
        SyntaxNodeAnalysisContext context)
    {
        var candidates = LocalsDeclaredBefore(block, body, context);
        var retained = new HashSet<ILocalSymbol>(SymbolEqualityComparer.Default);

        foreach (var node in body.DescendantNodesAndSelf())
        {
            if (node is not AssignmentExpressionSyntax assignment
                || !assignment.IsKind(SyntaxKind.SimpleAssignmentExpression)
                || context.SemanticModel.GetSymbolInfo(assignment.Left, context.CancellationToken).Symbol is not ILocalSymbol local
                || !candidates.Contains(local))
            {
                continue;
            }

            Track(retained, assignment, local, body, owner, context);
        }

        return retained;
    }

    private static void Track(
        HashSet<ILocalSymbol> retained,
        AssignmentExpressionSyntax assignment,
        ILocalSymbol local,
        StatementSyntax body,
        ISymbol owner,
        SyntaxNodeAnalysisContext context)
    {
        if (IsOwnerMemory(assignment.Right, owner, context))
        {
            _ = retained.Add(local);
            return;
        }

        if (!IsUnconditionalStatement(assignment, body)
            || !ClearsAlias(assignment.Right))
        {
            return;
        }

        _ = retained.Remove(local);
    }

    private static bool IsUnconditionalStatement(AssignmentExpressionSyntax assignment, StatementSyntax body)
    {
        return assignment.Parent is ExpressionStatementSyntax statement
               && (ReferenceEquals(statement, body) || ReferenceEquals(statement.Parent, body));
    }

    private static bool ClearsAlias(ExpressionSyntax right)
    {
        var value = ExpressionUnwrapper.Parentheses(right);

        return value is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax access }
                   && string.Equals(access.Name.Identifier.ValueText, ToArrayMethodName, StringComparison.Ordinal)
               || value is LiteralExpressionSyntax
                   or DefaultExpressionSyntax
                   or ObjectCreationExpressionSyntax
                   or ImplicitObjectCreationExpressionSyntax
                   or ArrayCreationExpressionSyntax
                   or ImplicitArrayCreationExpressionSyntax
                   or CollectionExpressionSyntax;
    }

    private static HashSet<ILocalSymbol> LocalsDeclaredBefore(
        BlockSyntax block,
        StatementSyntax body,
        SyntaxNodeAnalysisContext context)
    {
        var locals = new HashSet<ILocalSymbol>(SymbolEqualityComparer.Default);

        foreach (var statement in block.Statements)
        {
            if (statement.SpanStart >= body.SpanStart)
            {
                break;
            }

            if (statement is not LocalDeclarationStatementSyntax declaration)
            {
                continue;
            }

            foreach (var variable in declaration.Declaration.Variables)
            {
                if (context.SemanticModel.GetDeclaredSymbol(variable, context.CancellationToken) is ILocalSymbol local)
                {
                    locals.Add(local);
                }
            }
        }

        return locals;
    }

    private static bool IsOwnerMemory(
        ExpressionSyntax expression,
        ISymbol owner,
        SyntaxNodeAnalysisContext context)
    {
        var value = ExpressionUnwrapper.Parentheses(expression);

        return value is MemberAccessExpressionSyntax access
            ? IsMemoryAccess(access, owner, context)
            : IsSliceOfMemory(value, owner, context);
    }

    private static bool IsMemoryAccess(
        MemberAccessExpressionSyntax access,
        ISymbol owner,
        SyntaxNodeAnalysisContext context)
    {
        return string.Equals(access.Name.Identifier.ValueText, MemoryPropertyName, StringComparison.Ordinal)
               && IsSameSymbol(access.Expression, owner, context);
    }

    private static bool IsSliceOfMemory(
        ExpressionSyntax value,
        ISymbol owner,
        SyntaxNodeAnalysisContext context)
    {
        if (value is not InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax call }
            || !string.Equals(call.Name.Identifier.ValueText, SliceMethodName, StringComparison.Ordinal)
            || call.Expression is not MemberAccessExpressionSyntax sliceOwner)
        {
            return false;
        }

        return IsMemoryAccess(sliceOwner, owner, context);
    }

    private static bool IsSameSymbol(
        ExpressionSyntax expression,
        ISymbol owner,
        SyntaxNodeAnalysisContext context)
    {
        return SymbolEqualityComparer.Default.Equals(
            context.SemanticModel.GetSymbolInfo(expression, context.CancellationToken).Symbol,
            owner);
    }

    private static void ReportFirstUse(
        BlockSyntax block,
        UsingStatementSyntax usingStatement,
        HashSet<ILocalSymbol> retained,
        SyntaxNodeAnalysisContext context)
    {
        var start = usingStatement.Span.End;

        foreach (var node in block.DescendantNodes())
        {
            if (node.SpanStart < start || node is not IdentifierNameSyntax identifier)
            {
                continue;
            }

            if (context.SemanticModel.GetSymbolInfo(identifier, context.CancellationToken).Symbol is not ILocalSymbol local
                || !retained.Contains(local))
            {
                continue;
            }

            if (IsWrite(identifier))
            {
                _ = retained.Remove(local);
                continue;
            }

            context.ReportDiagnostic(Diagnostic.Create(Rule, identifier.GetLocation(), local.Name));
            return;
        }
    }

    private static bool IsWrite(IdentifierNameSyntax identifier)
    {
        if (identifier.Parent is ArgumentSyntax argument
            && argument.RefKindKeyword.IsKind(SyntaxKind.OutKeyword))
        {
            return true;
        }

        SyntaxNode target = identifier;

        while (target.Parent is ArgumentSyntax { Parent: TupleExpressionSyntax tuple }
               && tuple.Parent is not null)
        {
            target = tuple;
        }

        return target.Parent switch
        {
            AssignmentExpressionSyntax assignment => ReferenceEquals(assignment.Left, target),
            VariableDeclaratorSyntax => true,
            PrefixUnaryExpressionSyntax => true,
            PostfixUnaryExpressionSyntax => true,
            _ => false,
        };
    }

    private static bool IsOwner(
        ITypeSymbol? type,
        INamedTypeSymbol? memoryOwner,
        INamedTypeSymbol? memoryManager)
    {
        if (type is null)
        {
            return false;
        }

        if (memoryManager is not null && DerivesFromDefinition(type, memoryManager))
        {
            return true;
        }

        if (memoryOwner is null)
        {
            return false;
        }

        foreach (var @interface in type.AllInterfaces)
        {
            if (SymbolEqualityComparer.Default.Equals(@interface.OriginalDefinition, memoryOwner))
            {
                return true;
            }
        }

        return SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, memoryOwner);
    }

    private static bool DerivesFromDefinition(ITypeSymbol type, INamedTypeSymbol definition)
    {
        if (SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, definition))
        {
            return true;
        }

        return TypeSymbols.WalkBaseTypes(
            type,
            current => SymbolEqualityComparer.Default.Equals(current.OriginalDefinition, definition),
            includeSelf: false);
    }
}
