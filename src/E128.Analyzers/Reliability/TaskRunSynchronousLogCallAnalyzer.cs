using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Reliability;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TaskRunSynchronousLogCallAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128387";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Task.Run wraps a single log call",
        "Call the logger directly instead of awaiting Task.Run around one log call",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "Awaiting Task.Run around a delegate that only writes one log entry queues microseconds of work to the thread pool and resumes the caller afterward. Call the logging method directly.");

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
            if (!SyntaxTokenScan.ContainsAny(start.Compilation, ["Run"], start.CancellationToken))
            {
                return;
            }

            var task = FrameworkTypes.ResolveUnique(start.Compilation, "System.Threading.Tasks.Task");
            var loggerExtensions = FrameworkTypes.ResolveUnique(start.Compilation, "Microsoft.Extensions.Logging.LoggerExtensions");
            var logger = FrameworkTypes.ResolveUnique(start.Compilation, "Microsoft.Extensions.Logging.ILogger");
            var loggerMessage = FrameworkTypes.ResolveUnique(start.Compilation, "Microsoft.Extensions.Logging.LoggerMessageAttribute");
            if (task is null || (loggerExtensions is null && logger is null && loggerMessage is null))
            {
                return;
            }

            start.RegisterOperationAction(
                operationContext => AnalyzeInvocation(operationContext, task, loggerExtensions, logger, loggerMessage),
                OperationKind.Invocation);
        });
    }

    private static void AnalyzeInvocation(
        OperationAnalysisContext context,
        INamedTypeSymbol task,
        INamedTypeSymbol? loggerExtensions,
        INamedTypeSymbol? logger,
        INamedTypeSymbol? loggerMessage)
    {
        var invocation = (IInvocationOperation)context.Operation;
        if (!string.Equals(invocation.TargetMethod.Name, "Run", StringComparison.Ordinal)
            || !SymbolEqualityComparer.Default.Equals(invocation.TargetMethod.ContainingType, task)
            || invocation.Arguments.Length is not 1
            || !IsAwaited(invocation)
            || StripConversions(invocation.Arguments[0].Value) is not IDelegateCreationOperation { Target: IAnonymousFunctionOperation { Symbol.IsAsync: false } lambda }
            || SingleCall(lambda) is not { } call
            || !IsLogCall(call.TargetMethod, loggerExtensions, logger, loggerMessage)
            || EvaluatesACall(call))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.Syntax.GetLocation()));
    }

    private static bool EvaluatesACall(IInvocationOperation logCall)
    {
        foreach (var argument in logCall.Arguments)
        {
            if (ContainsCall(argument.Value))
            {
                return true;
            }
        }

        return logCall.Instance is not null && ContainsCall(logCall.Instance);
    }

    private static bool ContainsCall(IOperation operation)
    {
        if (operation is IInvocationOperation or IObjectCreationOperation or IAwaitOperation)
        {
            return true;
        }

        foreach (var child in operation.ChildOperations)
        {
            if (ContainsCall(child))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsAwaited(IInvocationOperation run)
    {
        var parent = run.Parent;
        if (parent is IInvocationOperation configured
            && string.Equals(configured.TargetMethod.Name, "ConfigureAwait", StringComparison.Ordinal))
        {
            parent = configured.Parent;
        }

        return parent is IAwaitOperation;
    }

    private static IInvocationOperation? SingleCall(IAnonymousFunctionOperation lambda)
    {
        IOperation? only = null;
        foreach (var operation in lambda.Body.Operations)
        {
            if (operation is IReturnOperation { IsImplicit: true, ReturnedValue: null })
            {
                continue;
            }

            if (only is not null)
            {
                return null;
            }

            only = operation;
        }

        var expression = only switch
        {
            IExpressionStatementOperation statement => statement.Operation,
            IReturnOperation { ReturnedValue: { } value } => value,
            _ => null,
        };

        return StripConversions(expression) as IInvocationOperation;
    }

    private static IOperation? StripConversions(IOperation? operation)
    {
        while (operation is IConversionOperation conversion)
        {
            operation = conversion.Operand;
        }

        return operation;
    }

    private static bool IsLogCall(IMethodSymbol method, INamedTypeSymbol? loggerExtensions, INamedTypeSymbol? logger, INamedTypeSymbol? loggerMessage)
    {
        if (loggerExtensions is not null && SymbolEqualityComparer.Default.Equals(method.ContainingType, loggerExtensions))
        {
            return method.Name.StartsWith("Log", StringComparison.Ordinal);
        }

        if (logger is not null
            && string.Equals(method.Name, "Log", StringComparison.Ordinal)
            && SymbolEqualityComparer.Default.Equals(method.ContainingType.OriginalDefinition, logger))
        {
            return true;
        }

        if (loggerMessage is null)
        {
            return false;
        }

        foreach (var attribute in (method.PartialDefinitionPart ?? method).GetAttributes())
        {
            if (SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, loggerMessage))
            {
                return true;
            }
        }

        return false;
    }
}
