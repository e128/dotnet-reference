using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128162: Reports a read of a local after the same block calls
///     <c lang="csharp">Dispose()</c> on it. The object throws
///     <c lang="csharp">ObjectDisposedException</c> on the next member call that needs its state.
/// </summary>
/// <remarks>
///     The rule reads an explicit call in one block. A dispose at the end of a
///     <c lang="csharp">using</c> scope stays out, because the scope holds no later statement.
///     A read inside a nested lambda or local function stays out, because the block
///     order does not give the time that body runs. A method group passed as an
///     argument, such as an assertion helper, stays out, because the delegate runs later.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UseAfterDisposeAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128162";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Local used after an explicit Dispose",
        "'{0}' is used after it is disposed",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "An object that Dispose already released throws ObjectDisposedException on the next " +
        "member call that reads its state. Reach the value you need before the Dispose call, or " +
        "let a using statement end the scope.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeDispose, SyntaxKind.InvocationExpression);
    }

    private static void AnalyzeDispose(SyntaxNodeAnalysisContext context)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;

        if (invocation.Expression is not MemberAccessExpressionSyntax
            {
                Name.Identifier.ValueText: "Dispose",
                Expression: IdentifierNameSyntax receiver
            }
            || invocation.ArgumentList.Arguments.Count is not 0)
        {
            return;
        }

        var model = context.SemanticModel;

        if (model.GetSymbolInfo(receiver, context.CancellationToken).Symbol is not ILocalSymbol local)
        {
            return;
        }

        if (invocation.Parent is not ExpressionStatementSyntax { Parent: BlockSyntax block })
        {
            return;
        }

        var usage = FindUseAfterDispose(block, local, model, invocation.Span.End, context.CancellationToken);
        if (usage is null)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, usage.GetLocation(), local.Name));
    }

    private static IdentifierNameSyntax? FindUseAfterDispose(
        BlockSyntax block,
        ILocalSymbol local,
        SemanticModel model,
        int disposeEnd,
        CancellationToken cancellationToken)
    {
        foreach (var identifier in block.DescendantNodes().OfType<IdentifierNameSyntax>())
        {
            if (!IsReadOfLocal(identifier, local, model, disposeEnd, block, cancellationToken))
            {
                continue;
            }

            if (IsWriteReference(identifier))
            {
                return null;
            }

            if (!IsDisposeReceiver(identifier)
                && IsMemberAccessReceiver(identifier)
                && !IsMethodGroupArgument(identifier, model, cancellationToken)
                && !IsSafeMemoryStreamCall(identifier, model, cancellationToken)
                && !IsCollectionRemoveArgument(identifier, model, cancellationToken))
            {
                return identifier;
            }
        }

        return null;
    }

    private static bool IsWriteReference(IdentifierNameSyntax identifier)
    {
        return (identifier.Parent is AssignmentExpressionSyntax assignment
                && assignment.Left == identifier)
               || identifier.Parent is ArgumentSyntax { RefKindKeyword.RawKind: not (int)SyntaxKind.None };
    }

    private static bool IsReadOfLocal(
        IdentifierNameSyntax identifier,
        ILocalSymbol local,
        SemanticModel model,
        int disposeEnd,
        BlockSyntax block,
        CancellationToken cancellationToken)
    {
        return identifier.SpanStart >= disposeEnd
               && !SyntaxBoundary.IsInsideNestedFunction(identifier, block)
               && SymbolEqualityComparer.Default.Equals(
                   model.GetSymbolInfo(identifier, cancellationToken).Symbol,
                   local);
    }

    private static bool IsMemberAccessReceiver(IdentifierNameSyntax identifier)
    {
        if (identifier.Parent is not MemberAccessExpressionSyntax access || access.Expression != identifier)
        {
            return false;
        }

        foreach (var ancestor in identifier.Ancestors())
        {
            if (ancestor is InvocationExpressionSyntax { Expression: IdentifierNameSyntax nameofName }
                && string.Equals(nameofName.Identifier.ValueText, "nameof", StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsDisposeReceiver(IdentifierNameSyntax identifier)
    {
        return identifier.Parent is MemberAccessExpressionSyntax access
               && string.Equals(access.Name.Identifier.ValueText, "Dispose", StringComparison.Ordinal)
               && access.Parent is InvocationExpressionSyntax;
    }

    /// <summary>
    ///     MemoryStream.ToArray and MemoryStream.GetBuffer are documented to work after the stream is
    ///     closed, so a call to either does not count as a use after dispose.
    /// </summary>
    private static bool IsSafeMemoryStreamCall(
        IdentifierNameSyntax identifier,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        if (identifier.Parent is not MemberAccessExpressionSyntax access
            || access.Name.Identifier.ValueText is not ("ToArray" or "GetBuffer")
            || model.GetSymbolInfo(access, cancellationToken).Symbol is not IMethodSymbol method)
        {
            return false;
        }

        var memoryStream = model.Compilation.GetTypeByMetadataName("System.IO.MemoryStream");
        for (var type = method.ContainingType; type is not null; type = type.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(type, memoryStream))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     Removing the disposed value from a collection only reads its identity, by reference
    ///     equality or <c lang="csharp">Equals</c>, so the collection never uses the released
    ///     resource.
    /// </summary>
    private static bool IsCollectionRemoveArgument(
        IdentifierNameSyntax identifier,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        if (identifier.Ancestors().OfType<ArgumentSyntax>().FirstOrDefault() is not { } argument
            || argument.Parent?.Parent is not InvocationExpressionSyntax invocation
            || !IsDirectArgumentValue(argument.Expression, identifier)
            || model.GetSymbolInfo(invocation, cancellationToken).Symbol is not IMethodSymbol method)
        {
            return false;
        }

        var original = method.ReducedFrom ?? method;
        return IsSingleParameterRemove(original)
               && (ImplementsOpenInterface(original.ContainingType, "System.Collections.Generic.ICollection`1")
                   || ImplementsOpenInterface(original.ContainingType, "System.Collections.Generic.IDictionary`2"));
    }

    private static bool IsSingleParameterRemove(IMethodSymbol method)
    {
        return string.Equals(method.Name, "Remove", StringComparison.Ordinal)
               && method.Parameters.Length is 1
               && method.Parameters[0].RefKind is RefKind.None;
    }

    private static bool IsDirectArgumentValue(ExpressionSyntax expression, IdentifierNameSyntax identifier)
    {
        var current = expression;
        while (true)
        {
            if (ReferenceEquals(current, identifier))
            {
                return true;
            }

            current = current switch
            {
                ParenthesizedExpressionSyntax parenthesized => parenthesized.Expression,
                CastExpressionSyntax cast => cast.Expression,
                _ => null
            };

            if (current is null)
            {
                return false;
            }
        }
    }

    private static bool ImplementsOpenInterface(INamedTypeSymbol? type, string metadataName)
    {
        if (type is null)
        {
            return false;
        }

        foreach (var implemented in type.AllInterfaces)
        {
            var definition = implemented.OriginalDefinition;
            var fullName = definition.ContainingNamespace?.ToDisplayString()
                           + "."
                           + definition.MetadataName;

            if (string.Equals(fullName, metadataName, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsMethodGroupArgument(
        IdentifierNameSyntax identifier,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        return identifier.Parent is MemberAccessExpressionSyntax access
               && access.Expression == identifier
               && access.Parent is ArgumentSyntax
               && model.GetSymbolInfo(access, cancellationToken).Symbol is IMethodSymbol;
    }
}
