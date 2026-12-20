using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Security;

/// <summary>
///     E128263: A containment test compares a resolved path to a root with
///     <c lang="csharp">StartsWith</c> and no directory separator. A sibling whose name
///     extends the root name passes the test and escapes the directory.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PathContainmentPrefixAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128263";

    internal const string StartsWithName = "StartsWith";

    internal const string GetFullPathName = "GetFullPath";

    internal const string FullNamePropertyName = "FullName";

    internal const string DirectorySeparatorName = "DirectorySeparatorChar";

    internal const string AltDirectorySeparatorName = "AltDirectorySeparatorChar";

    private const string FileSystemInfoMetadataName = "System.IO.FileSystemInfo";

    private const string PathMetadataName = "System.IO.Path";

    private const int MaxDepth = 8;

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Containment test compares a root with no directory separator",
        "Containment test compares a path to '{0}' with no directory separator: append Path.DirectorySeparatorChar so a sibling name cannot pass",
        "E128-Security",
        DiagnosticSeverity.Warning,
        true,
        "A StartsWith test on a resolved path accepts a sibling whose name extends the root name. Append Path.DirectorySeparatorChar to the root before the comparison.");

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
            var path = start.Compilation.GetTypeByMetadataName(PathMetadataName);

            if (path is null)
            {
                return;
            }

            var fileSystemInfo = start.Compilation.GetTypeByMetadataName(FileSystemInfoMetadataName);

            start.RegisterSyntaxNodeAction(
                node => Analyze(node, path, fileSystemInfo),
                SyntaxKind.InvocationExpression);
        });
    }

    private static void Analyze(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol path,
        INamedTypeSymbol? fileSystemInfo)
    {
        if (context.Node is not InvocationExpressionSyntax invocation
            || invocation.Expression is not MemberAccessExpressionSyntax memberAccess
            || !TryGetStringRoot(invocation, context, out var root))
        {
            return;
        }

        if (!ShouldReport(memberAccess.Expression, root, context, path, fileSystemInfo))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.GetLocation(), root.ToString()));
    }

    private static bool ShouldReport(
        ExpressionSyntax receiver,
        ExpressionSyntax root,
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol path,
        INamedTypeSymbol? fileSystemInfo)
    {
        var trace = new Trace(context.SemanticModel, path, fileSystemInfo, context.CancellationToken);

        return IsResolvedPath(receiver, trace, 0)
               && !IsSafeRoot(root, context.SemanticModel, path, 0, context.CancellationToken);
    }

    private static bool TryGetStringRoot(
        InvocationExpressionSyntax invocation,
        SyntaxNodeAnalysisContext context,
        [NotNullWhen(true)] out ExpressionSyntax? root)
    {
        root = null;

        return IsStringStartsWith(invocation, context) && TryGetValueArgument(invocation, out root);
    }

    private static bool IsStringStartsWith(
        InvocationExpressionSyntax invocation,
        SyntaxNodeAnalysisContext context)
    {
        return context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is IMethodSymbol method
               && method.ContainingType?.SpecialType is SpecialType.System_String
               && string.Equals(method.Name, StartsWithName, StringComparison.Ordinal)
               && !method.Parameters.IsEmpty
               && method.Parameters[0].Type.SpecialType is SpecialType.System_String;
    }

    private static bool TryGetValueArgument(
        InvocationExpressionSyntax invocation,
        [NotNullWhen(true)] out ExpressionSyntax? root)
    {
        root = null;

        foreach (var argument in invocation.ArgumentList.Arguments)
        {
            var name = argument.NameColon?.Name.Identifier.ValueText;

            if (name is null || string.Equals(name, "value", StringComparison.Ordinal))
            {
                root = argument.Expression;
                return true;
            }
        }

        return false;
    }

    private static bool IsResolvedPath(ExpressionSyntax expression, Trace trace, int depth)
    {
        if (depth > MaxDepth)
        {
            return false;
        }

        var value = ExpressionUnwrapper.Parentheses(expression);

        if (value is InvocationExpressionSyntax invocation && IsGetFullPath(invocation, trace))
        {
            return true;
        }

        if (value is MemberAccessExpressionSyntax access && IsFullName(access, trace))
        {
            return true;
        }

        if (trace.Model.GetSymbolInfo(value, trace.CancellationToken).Symbol is not { } symbol)
        {
            return false;
        }

        if (symbol is ILocalSymbol local)
        {
            return IsResolvedLocal(value, local, trace, depth);
        }

        return symbol is IFieldSymbol or IPropertySymbol
               && IsResolvedMember(value, symbol, trace, depth);
    }

    private static bool IsResolvedLocal(ExpressionSyntax use, ILocalSymbol local, Trace trace, int depth)
    {
        if (!trace.Visited.Add(local))
        {
            return false;
        }

        var last = LastWrittenValue(use, local, trace.Model, trace.CancellationToken);

        return last is not null && IsResolvedPath(last, trace, depth + 1);
    }

    private static bool IsResolvedMember(ExpressionSyntax use, ISymbol symbol, Trace trace, int depth)
    {
        var last = LastWrittenValue(use, symbol, trace.Model, trace.CancellationToken);

        return last is not null && IsResolvedPath(last, trace, depth + 1);
    }

    private static bool IsGetFullPath(InvocationExpressionSyntax invocation, Trace trace)
    {
        return trace.Model.GetSymbolInfo(invocation, trace.CancellationToken).Symbol is IMethodSymbol method
               && string.Equals(method.Name, GetFullPathName, StringComparison.Ordinal)
               && SymbolEqualityComparer.Default.Equals(method.ContainingType, trace.Path);
    }

    private static bool IsFullName(MemberAccessExpressionSyntax access, Trace trace)
    {
        return string.Equals(access.Name.Identifier.ValueText, FullNamePropertyName, StringComparison.Ordinal)
               && trace.Model.GetSymbolInfo(access, trace.CancellationToken).Symbol is IPropertySymbol property
               && trace.FileSystemInfo is not null
               && TypeSymbols.DerivesFrom(property.ContainingType, trace.FileSystemInfo);
    }

    private static ExpressionSyntax? LastWrittenValue(
        SyntaxNode use,
        ISymbol symbol,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        var assignment = LastAssignment(use, symbol, model, cancellationToken);
        var initializer = DeclaratorInitializer(symbol, use, cancellationToken);

        return initializer is not null && (assignment is null || initializer.SpanStart > assignment.SpanStart)
            ? initializer
            : assignment;
    }

    private static ExpressionSyntax? LastAssignment(
        SyntaxNode use,
        ISymbol symbol,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        ExpressionSyntax? last = null;
        var position = -1;
        var block = FunctionBlock(use);

        if (block is null)
        {
            return null;
        }

        foreach (var assignment in block.DescendantNodes().OfType<AssignmentExpressionSyntax>())
        {
            if (!IsAssignmentTo(assignment, use, symbol, model, cancellationToken))
            {
                continue;
            }

            if (assignment.SpanStart > position)
            {
                last = assignment.Right;
                position = assignment.SpanStart;
            }
        }

        return last;
    }

    private static bool IsAssignmentTo(
        AssignmentExpressionSyntax assignment,
        SyntaxNode use,
        ISymbol symbol,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        return assignment.Span.End <= use.SpanStart
               && assignment.IsKind(SyntaxKind.SimpleAssignmentExpression)
               && SymbolEqualityComparer.Default.Equals(
                   model.GetSymbolInfo(assignment.Left, cancellationToken).Symbol,
                   symbol);
    }

    private static BlockSyntax? FunctionBlock(SyntaxNode use)
    {
        BlockSyntax? outermost = null;

        for (var current = use.Parent; current is not null; current = current.Parent)
        {
            if (current is BlockSyntax block)
            {
                outermost = block;
                continue;
            }

            if (IsClosure(current) || current is BaseMethodDeclarationSyntax or AccessorDeclarationSyntax)
            {
                break;
            }
        }

        return outermost;
    }

    private static ExpressionSyntax? DeclaratorInitializer(
        ISymbol symbol,
        SyntaxNode use,
        CancellationToken cancellationToken)
    {
        foreach (var reference in symbol.DeclaringSyntaxReferences)
        {
            if (!ReferenceEquals(reference.SyntaxTree, use.SyntaxTree))
            {
                continue;
            }

            var syntax = reference.GetSyntax(cancellationToken);

            if (syntax is VariableDeclaratorSyntax { Initializer.Value: { } value }
                && value.SpanStart <= use.SpanStart)
            {
                return value;
            }

            if (syntax is PropertyDeclarationSyntax { Initializer.Value: { } propertyValue }
                && propertyValue.SpanStart <= use.SpanStart)
            {
                return propertyValue;
            }
        }

        return null;
    }

    private static bool IsSafeRoot(
        ExpressionSyntax expression,
        SemanticModel model,
        INamedTypeSymbol path,
        int depth,
        CancellationToken cancellationToken)
    {
        if (depth > MaxDepth)
        {
            return false;
        }

        var value = ExpressionUnwrapper.Parentheses(expression);

        if (IsSafeValue(value, model, path, cancellationToken))
        {
            return true;
        }

        if (model.GetSymbolInfo(value, cancellationToken).Symbol is not { } symbol)
        {
            return false;
        }

        if (symbol is ILocalSymbol)
        {
            return IsSafeLocal(expression, symbol, model, path, cancellationToken);
        }

        if (symbol is IParameterSymbol parameter)
        {
            return IsSafeLocal(expression, parameter, model, path, cancellationToken)
                   || AllCallersPassSafeRoot(parameter, expression, model, path, depth, cancellationToken);
        }

        return symbol is IFieldSymbol or IPropertySymbol
               && AllWritesSafe(symbol, model, path, cancellationToken);
    }

    private static bool AllCallersPassSafeRoot(
        IParameterSymbol parameter,
        ExpressionSyntax use,
        SemanticModel model,
        INamedTypeSymbol path,
        int depth,
        CancellationToken cancellationToken)
    {
        if (!TryGetLocalMethod(parameter, use, cancellationToken, out var method) || method is null)
        {
            return false;
        }

        var found = false;
        foreach (var invocation in use.SyntaxTree.GetRoot(cancellationToken)
                     .DescendantNodes()
                     .OfType<InvocationExpressionSyntax>())
        {
            var callState = CallPassesSafeRoot(invocation, method, parameter, model, path, depth, cancellationToken);
            if (callState is false)
            {
                return false;
            }

            found |= callState is true;
        }

        return found;
    }

    private static bool TryGetLocalMethod(
        IParameterSymbol parameter,
        ExpressionSyntax use,
        CancellationToken cancellationToken,
        out IMethodSymbol? method)
    {
        method = parameter.ContainingSymbol as IMethodSymbol;

        return method is not null
               && !method.IsExtensionMethod
               && method.DeclaredAccessibility is Accessibility.Private
               && !ForeignPartMentions(method.ContainingType, method.Name, use.SyntaxTree, cancellationToken)
               && method.DeclaringSyntaxReferences.FirstOrDefault()?.SyntaxTree == use.SyntaxTree;
    }

    private static bool? CallPassesSafeRoot(
        InvocationExpressionSyntax invocation,
        IMethodSymbol method,
        IParameterSymbol parameter,
        SemanticModel model,
        INamedTypeSymbol path,
        int depth,
        CancellationToken cancellationToken)
    {
        if (model.GetSymbolInfo(invocation, cancellationToken).Symbol is not IMethodSymbol target
            || !SymbolEqualityComparer.Default.Equals(target.OriginalDefinition, method.OriginalDefinition))
        {
            return null;
        }

        if (!TryGetParameterArgument(invocation, parameter, out var argument))
        {
            return false;
        }

        return SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(argument, cancellationToken).Symbol, parameter)
            ? null
            : IsSafeRoot(argument, model, path, depth + 1, cancellationToken);
    }

    private static bool TryGetParameterArgument(
        InvocationExpressionSyntax invocation,
        IParameterSymbol parameter,
        [NotNullWhen(true)] out ExpressionSyntax? argument)
    {
        argument = null;
        var positional = 0;

        foreach (var candidate in invocation.ArgumentList.Arguments)
        {
            if (candidate.NameColon is { } name)
            {
                if (string.Equals(name.Name.Identifier.ValueText, parameter.Name, StringComparison.Ordinal))
                {
                    argument = candidate.Expression;
                    return true;
                }

                continue;
            }

            if (positional == parameter.Ordinal)
            {
                argument = candidate.Expression;
                return true;
            }

            positional++;
        }

        return false;
    }

    private static bool IsSafeLocal(
        ExpressionSyntax use,
        ISymbol symbol,
        SemanticModel model,
        INamedTypeSymbol path,
        CancellationToken cancellationToken)
    {
        var append = LastWriteAppendState(use, symbol, model, path, cancellationToken);
        if (append is not null)
        {
            return append is true;
        }

        var last = LastWrittenValue(use, symbol, model, cancellationToken);

        return last is not null && IsSafeValue(last, model, path, cancellationToken);
    }

    private static bool? LastWriteAppendState(
        ExpressionSyntax use,
        ISymbol symbol,
        SemanticModel model,
        INamedTypeSymbol path,
        CancellationToken cancellationToken)
    {
        var block = FunctionBlock(use);
        if (block is null)
        {
            return null;
        }

        var lastValue = LastWrittenValue(use, symbol, model, cancellationToken);
        var valuePosition = lastValue?.SpanStart ?? -1;
        var appendPosition = -1;
        var appendsSeparator = false;

        foreach (var assignment in block.DescendantNodes().OfType<AssignmentExpressionSyntax>())
        {
            if (!assignment.IsKind(SyntaxKind.AddAssignmentExpression)
                || assignment.Span.End > use.SpanStart
                || !SymbolEqualityComparer.Default.Equals(
                    model.GetSymbolInfo(assignment.Left, cancellationToken).Symbol,
                    symbol)
                || assignment.SpanStart <= valuePosition)
            {
                continue;
            }

            appendPosition = assignment.SpanStart;
            appendsSeparator = IsGuardedAppend(assignment, use, model, path, cancellationToken);
        }

        return appendPosition > valuePosition ? appendsSeparator : null;
    }

    private static bool IsGuardedAppend(
        AssignmentExpressionSyntax assignment,
        ExpressionSyntax use,
        SemanticModel model,
        INamedTypeSymbol path,
        CancellationToken cancellationToken)
    {
        if (!IsSeparator(assignment.Right, model, path, cancellationToken))
        {
            return false;
        }

        for (var current = assignment.Parent; current is not null; current = current.Parent)
        {
            if (AppendStateFor(current, assignment, use, model, path, cancellationToken) is { } state)
            {
                return state;
            }
        }

        return false;
    }

    private static bool? AppendStateFor(
        SyntaxNode current,
        AssignmentExpressionSyntax assignment,
        ExpressionSyntax use,
        SemanticModel model,
        INamedTypeSymbol path,
        CancellationToken cancellationToken)
    {
        if (IsTransparentNode(current))
        {
            return null;
        }

        if (current is IfStatementSyntax ifStatement)
        {
            return IsSafeIfAppend(ifStatement, assignment, model, path, cancellationToken) ? null : false;
        }

        if (IsClosure(current))
        {
            return current.Span.Contains(use.Span) ? null : false;
        }

        if (IsScopeBoundary(current))
        {
            return true;
        }

        return IsBlockingNode(current) ? false : null;
    }

    private static bool IsTransparentNode(SyntaxNode node)
    {
        return node is BlockSyntax
            or ExpressionStatementSyntax
            or LocalDeclarationStatementSyntax
            or ReturnStatementSyntax;
    }

    private static bool IsBlockingNode(SyntaxNode node)
    {
        return node is ConditionalExpressionSyntax or StatementSyntax;
    }

    private static bool IsClosure(SyntaxNode node)
    {
        return node is LambdaExpressionSyntax or AnonymousMethodExpressionSyntax or LocalFunctionStatementSyntax;
    }

    private static bool IsScopeBoundary(SyntaxNode node)
    {
        return node is MethodDeclarationSyntax or AccessorDeclarationSyntax or CompilationUnitSyntax;
    }

    private static bool IsSafeIfAppend(
        IfStatementSyntax ifStatement,
        AssignmentExpressionSyntax assignment,
        SemanticModel model,
        INamedTypeSymbol path,
        CancellationToken cancellationToken)
    {
        var test = SeparatorTest(ifStatement.Condition, assignment.Left, model, path, cancellationToken);
        if (test is null)
        {
            return false;
        }

        var inElse = ifStatement.Else is { } elseClause && elseClause.Span.Contains(assignment.Span);
        if (!inElse
            && ifStatement.Else is { } skippedClause
            && WritesSymbol(skippedClause.Statement, assignment.Left, model, cancellationToken))
        {
            return false;
        }

        return inElse ? test is true : test is false;
    }

    private static bool WritesSymbol(
        SyntaxNode branch,
        ExpressionSyntax target,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        var symbol = model.GetSymbolInfo(target, cancellationToken).Symbol;
        if (symbol is null)
        {
            return true;
        }

        foreach (var write in branch.DescendantNodes().OfType<AssignmentExpressionSyntax>())
        {
            if (SymbolEqualityComparer.Default.Equals(
                    model.GetSymbolInfo(write.Left, cancellationToken).Symbol,
                    symbol))
            {
                return true;
            }
        }

        return false;
    }

    private static bool AllWritesSafe(
        ISymbol symbol,
        SemanticModel model,
        INamedTypeSymbol path,
        CancellationToken cancellationToken)
    {
        var writes = Writes(symbol, model, cancellationToken);

        if (writes.Count is 0)
        {
            return false;
        }

        foreach (var write in writes)
        {
            if (!IsSafeValue(write, model, path, cancellationToken))
            {
                return false;
            }
        }

        return true;
    }

    private static List<ExpressionSyntax> Writes(
        ISymbol symbol,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        var writes = new List<ExpressionSyntax>();

        if (HasForeignDeclaration(symbol, model, cancellationToken))
        {
            return writes;
        }

        foreach (var reference in symbol.DeclaringSyntaxReferences)
        {
            var syntax = reference.GetSyntax(cancellationToken);

            if (syntax is VariableDeclaratorSyntax { Initializer.Value: { } value })
            {
                writes.Add(value);
            }

            if (syntax is PropertyDeclarationSyntax { Initializer.Value: { } propertyValue })
            {
                writes.Add(propertyValue);
            }
        }

        foreach (var containerReference in symbol.ContainingType?.DeclaringSyntaxReferences
                     ?? [])
        {
            if (ReferenceEquals(containerReference.SyntaxTree, model.SyntaxTree)
                && containerReference.GetSyntax(cancellationToken) is TypeDeclarationSyntax typeDeclaration)
            {
                AddAssignments(typeDeclaration, symbol, model, writes, cancellationToken);
            }
        }

        return writes;
    }

    private static bool HasForeignDeclaration(ISymbol symbol, SemanticModel model, CancellationToken cancellationToken)
    {
        return symbol.DeclaringSyntaxReferences.Any(reference => !ReferenceEquals(reference.SyntaxTree, model.SyntaxTree))
               || ForeignPartMentions(symbol.ContainingType, symbol.Name, model.SyntaxTree, cancellationToken);
    }

    private static bool ForeignPartMentions(
        INamedTypeSymbol? type,
        string name,
        SyntaxTree currentTree,
        CancellationToken cancellationToken)
    {
        foreach (var reference in type?.DeclaringSyntaxReferences ?? [])
        {
            if (ReferenceEquals(reference.SyntaxTree, currentTree))
            {
                continue;
            }

            var containsName = false;
            foreach (var identifier in reference.GetSyntax(cancellationToken).DescendantNodes().OfType<IdentifierNameSyntax>())
            {
                if (string.Equals(identifier.Identifier.ValueText, name, StringComparison.Ordinal))
                {
                    containsName = true;
                    break;
                }
            }

            if (containsName)
            {
                return true;
            }
        }

        return false;
    }

    private static void AddAssignments(
        TypeDeclarationSyntax typeDeclaration,
        ISymbol symbol,
        SemanticModel model,
        List<ExpressionSyntax> writes,
        CancellationToken cancellationToken)
    {
        foreach (var assignment in typeDeclaration.DescendantNodes().OfType<AssignmentExpressionSyntax>())
        {
            if (assignment.IsKind(SyntaxKind.SimpleAssignmentExpression)
                && SymbolEqualityComparer.Default.Equals(
                    model.GetSymbolInfo(assignment.Left, cancellationToken).Symbol,
                    symbol))
            {
                writes.Add(assignment.Right);
            }
        }
    }

    private static bool IsSafeValue(
        ExpressionSyntax expression,
        SemanticModel model,
        INamedTypeSymbol path,
        CancellationToken cancellationToken)
    {
        var value = ExpressionUnwrapper.Parentheses(expression);

        if (AppendsSeparator(value, model, path, cancellationToken))
        {
            return true;
        }

        if (value is ConditionalExpressionSyntax conditional)
        {
            return IsSafeConditional(conditional, model, path, cancellationToken);
        }

        if (value is InterpolatedStringExpressionSyntax interpolated)
        {
            return EndsWithSeparatorText(interpolated);
        }

        var constant = model.GetConstantValue(value, cancellationToken);

        return constant.HasValue
               && constant.Value is string text
               && (text.EndsWith("/", StringComparison.Ordinal) || text.EndsWith("\\", StringComparison.Ordinal));
    }

    private static bool IsSafeConditional(
        ConditionalExpressionSyntax conditional,
        SemanticModel model,
        INamedTypeSymbol path,
        CancellationToken cancellationToken)
    {
        var whenTrue = ExpressionUnwrapper.Parentheses(conditional.WhenTrue);
        var whenFalse = ExpressionUnwrapper.Parentheses(conditional.WhenFalse);
        var trueRoot = SeparatorAppendRoot(whenTrue, model, path, cancellationToken);
        var falseRoot = SeparatorAppendRoot(whenFalse, model, path, cancellationToken);

        if (trueRoot is not null
            && SameSymbol(trueRoot, whenFalse, model, cancellationToken)
            && SeparatorTest(conditional.Condition, trueRoot, model, path, cancellationToken) is false)
        {
            return true;
        }

        if (falseRoot is not null
            && SameSymbol(falseRoot, whenTrue, model, cancellationToken)
            && SeparatorTest(conditional.Condition, falseRoot, model, path, cancellationToken) is true)
        {
            return true;
        }

        return IsSafeValue(whenTrue, model, path, cancellationToken)
               && IsSafeValue(whenFalse, model, path, cancellationToken);
    }

    private static ExpressionSyntax? SeparatorAppendRoot(
        ExpressionSyntax expression,
        SemanticModel model,
        INamedTypeSymbol path,
        CancellationToken cancellationToken)
    {
        return expression is BinaryExpressionSyntax binary
               && binary.IsKind(SyntaxKind.AddExpression)
               && IsSeparator(binary.Right, model, path, cancellationToken)
            ? ExpressionUnwrapper.Parentheses(binary.Left)
            : null;
    }

    private static bool? SeparatorTest(
        ExpressionSyntax condition,
        ExpressionSyntax root,
        SemanticModel model,
        INamedTypeSymbol path,
        CancellationToken cancellationToken)
    {
        var value = ExpressionUnwrapper.Parentheses(condition);

        if (value is PrefixUnaryExpressionSyntax unary && unary.IsKind(SyntaxKind.LogicalNotExpression))
        {
            var inner = SeparatorTest(unary.Operand, root, model, path, cancellationToken);
            return inner is null ? null : !inner;
        }

        if (value is not InvocationExpressionSyntax invocation
            || model.GetSymbolInfo(invocation, cancellationToken).Symbol is not IMethodSymbol method)
        {
            return null;
        }

        if (IsEndsInDirectorySeparator(invocation, method, root, model, path, cancellationToken))
        {
            return true;
        }

        return IsEndsWithSeparator(invocation, method, root, model, path, cancellationToken) ? true : null;
    }

    private static bool IsEndsInDirectorySeparator(
        InvocationExpressionSyntax invocation,
        IMethodSymbol method,
        ExpressionSyntax root,
        SemanticModel model,
        INamedTypeSymbol path,
        CancellationToken cancellationToken)
    {
        return string.Equals(method.Name, "EndsInDirectorySeparator", StringComparison.Ordinal)
               && SymbolEqualityComparer.Default.Equals(method.ContainingType, path)
               && invocation.ArgumentList.Arguments.Count is 1
               && SameSymbol(invocation.ArgumentList.Arguments[0].Expression, root, model, cancellationToken);
    }

    private static bool IsEndsWithSeparator(
        InvocationExpressionSyntax invocation,
        IMethodSymbol method,
        ExpressionSyntax root,
        SemanticModel model,
        INamedTypeSymbol path,
        CancellationToken cancellationToken)
    {
        return string.Equals(method.Name, "EndsWith", StringComparison.Ordinal)
               && method.ContainingType?.SpecialType is SpecialType.System_String
               && invocation.Expression is MemberAccessExpressionSyntax access
               && invocation.ArgumentList.Arguments.Count > 0
               && SameSymbol(access.Expression, root, model, cancellationToken)
               && IsSeparator(invocation.ArgumentList.Arguments[0].Expression, model, path, cancellationToken);
    }

    private static bool SameSymbol(
        ExpressionSyntax first,
        ExpressionSyntax second,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        var symbol = model.GetSymbolInfo(ExpressionUnwrapper.Parentheses(first), cancellationToken).Symbol;

        return symbol is not null
               && SymbolEqualityComparer.Default.Equals(
                   symbol,
                   model.GetSymbolInfo(ExpressionUnwrapper.Parentheses(second), cancellationToken).Symbol);
    }

    private static bool AppendsSeparator(
        ExpressionSyntax expression,
        SemanticModel model,
        INamedTypeSymbol path,
        CancellationToken cancellationToken)
    {
        return expression is BinaryExpressionSyntax binary
               && binary.IsKind(SyntaxKind.AddExpression)
               && IsSeparator(binary.Right, model, path, cancellationToken);
    }

    private static bool IsSeparator(
        ExpressionSyntax expression,
        SemanticModel model,
        INamedTypeSymbol path,
        CancellationToken cancellationToken)
    {
        var value = ExpressionUnwrapper.Parentheses(expression);

        if (value is MemberAccessExpressionSyntax access
            && IsSeparatorName(access.Name.Identifier.ValueText)
            && model.GetSymbolInfo(access, cancellationToken).Symbol is IFieldSymbol field
            && SymbolEqualityComparer.Default.Equals(field.ContainingType, path))
        {
            return true;
        }

        if (model.GetSymbolInfo(value, cancellationToken).Symbol is IFieldSymbol separatorField
            && IsStaticReadOnlySeparatorField(separatorField, model, cancellationToken))
        {
            return true;
        }

        var constant = model.GetConstantValue(value, cancellationToken);

        return constant.HasValue && IsSeparatorConstant(constant.Value);
    }

    private static bool IsStaticReadOnlySeparatorField(
        IFieldSymbol field,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        if (!field.IsStatic || !field.IsReadOnly)
        {
            return false;
        }

        foreach (var reference in field.DeclaringSyntaxReferences)
        {
            if (!ReferenceEquals(reference.SyntaxTree, model.SyntaxTree))
            {
                continue;
            }

            if (reference.GetSyntax(cancellationToken) is not VariableDeclaratorSyntax { Initializer.Value: { } initializer })
            {
                continue;
            }

            var constant = model.GetConstantValue(initializer, cancellationToken);
            if (constant.HasValue && IsSeparatorConstant(constant.Value))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsSeparatorConstant(object? value)
    {
        return value switch
        {
            string text => text.EndsWith("/", StringComparison.Ordinal)
                           || text.EndsWith("\\", StringComparison.Ordinal),
            char character => character is '/' or '\\',
            _ => false
        };
    }

    private static bool IsSeparatorName(string name)
    {
        return string.Equals(name, DirectorySeparatorName, StringComparison.Ordinal)
               || string.Equals(name, AltDirectorySeparatorName, StringComparison.Ordinal);
    }

    private static bool EndsWithSeparatorText(InterpolatedStringExpressionSyntax interpolated)
    {
        var contents = interpolated.Contents;

        if (contents.Count is 0
            || contents.Last() is not InterpolatedStringTextSyntax text)
        {
            return false;
        }

        var value = text.TextToken.ValueText;

        return value.EndsWith("/", StringComparison.Ordinal)
               || value.EndsWith("\\", StringComparison.Ordinal);
    }

    private sealed class Trace
    {
        public Trace(
            SemanticModel model,
            INamedTypeSymbol path,
            INamedTypeSymbol? fileSystemInfo,
            CancellationToken cancellationToken)
        {
            Model = model;
            Path = path;
            FileSystemInfo = fileSystemInfo;
            CancellationToken = cancellationToken;
            Visited = new HashSet<ILocalSymbol>(SymbolEqualityComparer.Default);
        }

        public SemanticModel Model { get; }

        public INamedTypeSymbol Path { get; }

        public INamedTypeSymbol? FileSystemInfo { get; }

        public CancellationToken CancellationToken { get; }

        public HashSet<ILocalSymbol> Visited { get; }
    }
}
