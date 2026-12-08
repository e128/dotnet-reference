using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128324: Flags a write to a static <c lang="csharp">ThreadStatic</c> member from a type
///     initializer. E128-owned equivalent of VSTHRD117 from
///     Microsoft.VisualStudio.Threading.Analyzers 18.12.1. The rule matches the same shape as the
///     SDK rule CA2019.
/// </summary>
/// <remarks>
///     A type initializer runs on one thread, so every other thread reads the default value. The
///     rule covers an inline field or auto-property initializer, and an assignment, compound
///     assignment, increment, decrement, deconstruction, event subscription, or
///     <c lang="csharp">ref</c> or <c lang="csharp">out</c> argument inside the static constructor
///     or a static initializer of the same type. An initializer that assigns the default value
///     reports at information severity. A write inside a lambda or local function is silent. The
///     rule carries no code fix, because the right per-thread initialization depends on the use.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ThreadStaticTypeInitializerWriteAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128324";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Avoid initializing ThreadStatic members in a type initializer",
        "The type initializer writes the ThreadStatic member '{0}' on one thread only. Every other thread reads the default value. Initialize the value on each thread.",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "A static constructor and a static initializer run once, on the thread that triggers them. Initialize a ThreadStatic value lazily where code reads it.");

    private static readonly DiagnosticDescriptor RedundantRule = new(
        DiagnosticId,
        "Avoid initializing ThreadStatic members in a type initializer",
        "The initializer of the ThreadStatic member '{0}' assigns the default value and has no effect. Remove it.",
        "E128-Reliability",
        DiagnosticSeverity.Info,
        true,
        "A ThreadStatic member starts at its default value on every thread, so an initializer that assigns the default value does nothing.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule, RedundantRule];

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
            if (ThreadStaticSymbols.TryCreate(start.Compilation) is not { } symbols)
            {
                return;
            }

            start.RegisterOperationAction(
                operationContext => AnalyzeAssignment(operationContext, symbols),
                OperationKind.SimpleAssignment,
                OperationKind.CompoundAssignment,
                OperationKind.CoalesceAssignment,
                OperationKind.DeconstructionAssignment);
            start.RegisterOperationAction(
                operationContext => AnalyzeIncrementOrDecrement(operationContext, symbols),
                OperationKind.Increment,
                OperationKind.Decrement);
            start.RegisterOperationAction(
                operationContext => AnalyzeEventAssignment(operationContext, symbols),
                OperationKind.EventAssignment);
            start.RegisterOperationAction(
                operationContext => AnalyzeArgument(operationContext, symbols),
                OperationKind.Argument);
            start.RegisterOperationAction(
                operationContext => AnalyzeFieldInitializer(operationContext, symbols),
                OperationKind.FieldInitializer);
            start.RegisterOperationAction(
                operationContext => AnalyzePropertyInitializer(operationContext, symbols),
                OperationKind.PropertyInitializer);
        });
    }

    private static void AnalyzeAssignment(OperationAnalysisContext context, ThreadStaticSymbols symbols)
    {
        var assignment = (IAssignmentOperation)context.Operation;
        ReportWrite(context, assignment, FindThreadStaticRoot(assignment.Target, symbols));
    }

    private static void AnalyzeIncrementOrDecrement(OperationAnalysisContext context, ThreadStaticSymbols symbols)
    {
        var operation = (IIncrementOrDecrementOperation)context.Operation;
        ReportWrite(context, operation, FindThreadStaticRoot(operation.Target, symbols));
    }

    private static void AnalyzeEventAssignment(OperationAnalysisContext context, ThreadStaticSymbols symbols)
    {
        var assignment = (IEventAssignmentOperation)context.Operation;
        if (assignment.EventReference is not IEventReferenceOperation { Event: { } subscribed }
            || !symbols.IsThreadStatic(subscribed))
        {
            return;
        }

        ReportWrite(context, assignment, subscribed);
    }

    private static void AnalyzeArgument(OperationAnalysisContext context, ThreadStaticSymbols symbols)
    {
        var argument = (IArgumentOperation)context.Operation;
        if (argument.Syntax is not ArgumentSyntax
            || argument.Parameter is not { RefKind: RefKind.Out or RefKind.Ref })
        {
            return;
        }

        ReportWrite(context, argument, FindThreadStaticRoot(argument.Value, symbols));
    }

    private static void AnalyzeFieldInitializer(OperationAnalysisContext context, ThreadStaticSymbols symbols)
    {
        var initializer = (IFieldInitializerOperation)context.Operation;
        var field = initializer.InitializedFields.FirstOrDefault(symbols.IsThreadStatic);
        if (field is null)
        {
            return;
        }

        ReportInitializer(context, initializer, field, field.Type);
    }

    private static void AnalyzePropertyInitializer(OperationAnalysisContext context, ThreadStaticSymbols symbols)
    {
        var initializer = (IPropertyInitializerOperation)context.Operation;
        var property = initializer.InitializedProperties.FirstOrDefault(symbols.IsThreadStatic);
        if (property is null)
        {
            return;
        }

        ReportInitializer(context, initializer, property, property.Type);
    }

    private static void ReportInitializer(
        OperationAnalysisContext context,
        ISymbolInitializerOperation initializer,
        ISymbol member,
        ITypeSymbol memberType)
    {
        var descriptor = IsDefaultValue(initializer.Value, memberType) ? RedundantRule : Rule;
        context.ReportDiagnostic(Diagnostic.Create(descriptor, initializer.Syntax.GetLocation(), member.Name));
    }

    private static void ReportWrite(OperationAnalysisContext context, IOperation operation, ISymbol? root)
    {
        if (root is null || !IsInTypeInitializerOf(context.ContainingSymbol, operation, root))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, operation.Syntax.GetLocation(), root.Name));
    }

    private static ISymbol? FindThreadStaticRoot(IOperation? target, ThreadStaticSymbols symbols)
    {
        var current = target;
        while (current is not null)
        {
            ISymbol member;
            IOperation? instance;
            switch (current)
            {
                case IFieldReferenceOperation fieldReference:
                    member = fieldReference.Field;
                    instance = fieldReference.Instance;
                    break;
                case IPropertyReferenceOperation propertyReference:
                    member = propertyReference.Property;
                    instance = propertyReference.Instance;
                    break;
                case ITupleOperation tuple:
                    return FindThreadStaticRootInTuple(tuple, symbols);
                default:
                    return null;
            }

            if (symbols.IsThreadStatic(member))
            {
                return member;
            }

            current = instance is { Type.IsValueType: true } ? instance : null;
        }

        return null;
    }

    private static ISymbol? FindThreadStaticRootInTuple(ITupleOperation tuple, ThreadStaticSymbols symbols)
    {
        foreach (var element in tuple.Elements)
        {
            if (FindThreadStaticRoot(element, symbols) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    private static bool IsInTypeInitializerOf(ISymbol owner, IOperation operation, ISymbol root)
    {
        return !IsInsideNestedFunction(operation)
               && IsTypeInitializerOwner(owner)
               && SymbolEqualityComparer.Default.Equals(
                   owner.ContainingType?.OriginalDefinition,
                   root.ContainingType?.OriginalDefinition);
    }

    private static bool IsInsideNestedFunction(IOperation operation)
    {
        for (var parent = operation.Parent; parent is not null; parent = parent.Parent)
        {
            if (parent is IAnonymousFunctionOperation or ILocalFunctionOperation)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsTypeInitializerOwner(ISymbol owner)
    {
        return owner switch
        {
            IMethodSymbol { MethodKind: MethodKind.StaticConstructor } => true,
            IFieldSymbol { IsStatic: true } => true,
            IPropertySymbol { IsStatic: true } => true,
            _ => false
        };
    }

    private static bool IsDefaultValue(IOperation value, ITypeSymbol memberType)
    {
        var current = value;
        while (current is IConversionOperation { IsImplicit: true } conversion)
        {
            current = conversion.Operand;
        }

        if (current is IDefaultValueOperation)
        {
            return true;
        }

        if (!current.ConstantValue.HasValue)
        {
            return false;
        }

        var constant = current.ConstantValue.Value;
        if (constant is null)
        {
            return true;
        }

        return !IsNullableOrReference(memberType) && IsZeroConstant(constant);
    }

    private static bool IsNullableOrReference(ITypeSymbol memberType)
    {
        return memberType.IsReferenceType
               || memberType is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T };
    }

    private static bool IsZeroConstant(object constant)
    {
        return constant switch
        {
            bool flag => !flag,
            char character => character is '\0',
            string => false,
            IConvertible number => Convert.ToDouble(number, CultureInfo.InvariantCulture) is 0d,
            _ => false
        };
    }
}
