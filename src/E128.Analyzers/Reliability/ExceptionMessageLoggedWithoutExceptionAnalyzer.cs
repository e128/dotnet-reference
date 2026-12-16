using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Reliability;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ExceptionMessageLoggedWithoutExceptionAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128396";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Exception message passed to a log method without the exception",
        "'{0}.Message' is logged without the exception, so the stack trace and inner exceptions are lost; pass the exception to the log method",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "A log call that receives only the Message of a caught exception drops the stack trace, the exception type " +
        "and the inner exceptions that a responder needs. The logging abstractions take the exception as its own " +
        "argument so that every sink can record it in full. Pass the exception to the log method.");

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
            var loggerExtensions = FrameworkTypes.ResolveUnique(start.Compilation, "Microsoft.Extensions.Logging.LoggerExtensions");
            var loggerInterface = FrameworkTypes.ResolveUnique(start.Compilation, "Microsoft.Extensions.Logging.ILogger");
            var loggerMessage = FrameworkTypes.ResolveUnique(start.Compilation, "Microsoft.Extensions.Logging.LoggerMessageAttribute");
            if (loggerExtensions is null && loggerMessage is null)
            {
                return;
            }

            var exceptions = MetadataTypes.Find(start.Compilation, "System.Exception");
            start.RegisterOperationAction(
                operationContext => AnalyzeInvocation(operationContext, exceptions, loggerExtensions, loggerInterface, loggerMessage),
                OperationKind.Invocation);
        });
    }

    private static void AnalyzeInvocation(
        OperationAnalysisContext context,
        ImmutableArray<INamedTypeSymbol> exceptions,
        INamedTypeSymbol? loggerExtensions,
        INamedTypeSymbol? loggerInterface,
        INamedTypeSymbol? loggerMessage)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var target = invocation.TargetMethod;
        if (!IsLogMethod(target, loggerExtensions, loggerInterface, loggerMessage)
            || target.Parameters.Any(parameter => DerivesFromException(parameter.Type, exceptions))
            || PassesException(invocation, exceptions))
        {
            return;
        }

        foreach (var argument in invocation.Arguments)
        {
            if (FindCaughtMessage(argument, invocation, exceptions, context.CancellationToken) is { } found)
            {
                if (RethrowsInEnclosingClause(invocation, context.CancellationToken))
                {
                    return;
                }

                context.ReportDiagnostic(Diagnostic.Create(
                    Rule,
                    found.Location,
                    found.Variable));
                return;
            }
        }
    }

    private static bool RethrowsInEnclosingClause(IInvocationOperation invocation, CancellationToken cancellationToken)
    {
        if (invocation.Syntax.Ancestors().OfType<CatchClauseSyntax>().FirstOrDefault() is not { } clause
            || clause.Block.Statements.LastOrDefault() is not ThrowStatementSyntax throwStatement)
        {
            return false;
        }

        if (throwStatement.Expression is null)
        {
            return true;
        }

        if (clause.Declaration is null
            || invocation.SemanticModel?.GetDeclaredSymbol(clause.Declaration, cancellationToken) is not ILocalSymbol caught)
        {
            return false;
        }

        foreach (var identifier in throwStatement.Expression.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>())
        {
            if (SymbolEqualityComparer.Default.Equals(invocation.SemanticModel.GetSymbolInfo(identifier, cancellationToken).Symbol, caught))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsLogMethod(
        IMethodSymbol target,
        INamedTypeSymbol? loggerExtensions,
        INamedTypeSymbol? loggerInterface,
        INamedTypeSymbol? loggerMessage)
    {
        if (loggerExtensions is not null
            && SymbolEqualityComparer.Default.Equals(target.ContainingType, loggerExtensions)
            && target.Name.StartsWith("Log", StringComparison.Ordinal))
        {
            return true;
        }

        if (loggerInterface is not null
            && string.Equals(target.Name, "Log", StringComparison.Ordinal)
            && SymbolEqualityComparer.Default.Equals(target.ContainingType, loggerInterface))
        {
            return true;
        }

        return loggerMessage is not null
               && target.GetAttributes().Any(attribute => SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, loggerMessage));
    }

    private static bool PassesException(IInvocationOperation invocation, ImmutableArray<INamedTypeSymbol> exceptions)
    {
        foreach (var argument in invocation.Arguments)
        {
            if (UnwrapConversions(argument.Value) is IArrayCreationOperation { Initializer: { } initializer })
            {
                if (initializer.ElementValues.Any(element => DerivesFromException(UnwrapConversions(element)?.Type, exceptions)))
                {
                    return true;
                }
            }
            else if (DerivesFromException(UnwrapConversions(argument.Value)?.Type, exceptions))
            {
                return true;
            }
        }

        return false;
    }

    private static (Location Location, string Variable)? FindCaughtMessage(
        IArgumentOperation argument,
        IInvocationOperation invocation,
        ImmutableArray<INamedTypeSymbol> exceptions,
        CancellationToken cancellationToken)
    {
        foreach (var operation in argument.Value.DescendantsAndSelf())
        {
            if (CaughtMessageOf(operation, invocation, exceptions, cancellationToken) is { } direct)
            {
                return (operation.Syntax.GetLocation(), direct);
            }

            if (operation is ILocalReferenceOperation reference
                && InitializerOf(reference.Local, invocation, cancellationToken) is { } initializer)
            {
                var indirect = FindCaughtMessage(initializer, invocation, exceptions, cancellationToken);
                if (indirect is not null)
                {
                    return (reference.Syntax.GetLocation(), indirect);
                }
            }
        }

        return null;
    }

    private static string? FindCaughtMessage(
        IOperation initializer,
        IInvocationOperation invocation,
        ImmutableArray<INamedTypeSymbol> exceptions,
        CancellationToken cancellationToken)
    {
        foreach (var inner in initializer.DescendantsAndSelf())
        {
            if (CaughtMessageOf(inner, invocation, exceptions, cancellationToken) is { } indirect)
            {
                return indirect;
            }
        }

        return null;
    }

    private static string? CaughtMessageOf(
        IOperation operation,
        IInvocationOperation invocation,
        ImmutableArray<INamedTypeSymbol> exceptions,
        CancellationToken cancellationToken)
    {
        if (operation is not IPropertyReferenceOperation { Instance: ILocalReferenceOperation local } property
            || !IsExceptionMessage(property, exceptions)
            || !IsCatchVariableOfEnclosingClause(local.Local, invocation.Syntax, cancellationToken))
        {
            return null;
        }

        return local.Local.Name;
    }

    private static IOperation? InitializerOf(ILocalSymbol local, IInvocationOperation invocation, CancellationToken cancellationToken)
    {
        if (local.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(cancellationToken) is not VariableDeclaratorSyntax { Initializer.Value: { } initializer } declarator
            || invocation.SemanticModel is not { } semanticModel
            || !invocation.Syntax.Ancestors().OfType<CatchClauseSyntax>().Any(clause => clause.Block.Span.Contains(declarator.Span))
            || ReassignedBefore(invocation, local, declarator, semanticModel, cancellationToken))
        {
            return null;
        }

        return semanticModel.GetOperation(initializer, cancellationToken);
    }

    private static bool ReassignedBefore(
        IInvocationOperation invocation,
        ILocalSymbol local,
        VariableDeclaratorSyntax declarator,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        var clause = invocation.Syntax.Ancestors().OfType<CatchClauseSyntax>()
            .FirstOrDefault(candidate => candidate.Block.Span.Contains(declarator.Span));
        if (clause is null)
        {
            return true;
        }

        foreach (var assignment in clause.Block.DescendantNodes().OfType<AssignmentExpressionSyntax>())
        {
            if (assignment.SpanStart <= declarator.SpanStart || assignment.SpanStart >= invocation.Syntax.SpanStart)
            {
                continue;
            }

            if (assignment.Left is IdentifierNameSyntax left
                && SymbolEqualityComparer.Default.Equals(semanticModel.GetSymbolInfo(left, cancellationToken).Symbol, local))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsExceptionMessage(IPropertyReferenceOperation property, ImmutableArray<INamedTypeSymbol> exceptions)
    {
        return string.Equals(property.Property.Name, "Message", StringComparison.Ordinal)
               && property.Property.Type.SpecialType is SpecialType.System_String
               && DerivesFromException(property.Property.ContainingType, exceptions);
    }

    private static bool IsCatchVariableOfEnclosingClause(ILocalSymbol local, SyntaxNode call, CancellationToken cancellationToken)
    {
        return local.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(cancellationToken) is CatchDeclarationSyntax { Parent: CatchClauseSyntax clause }
               && clause.Block.Span.Contains(call.Span);
    }

    private static bool DerivesFromException(ITypeSymbol? type, ImmutableArray<INamedTypeSymbol> exceptions)
    {
        return TypeHierarchy.DerivesFromAny(type, exceptions);
    }

    private static IOperation? UnwrapConversions(IOperation? operation)
    {
        while (operation is IConversionOperation conversion)
        {
            operation = conversion.Operand;
        }

        return operation;
    }
}
