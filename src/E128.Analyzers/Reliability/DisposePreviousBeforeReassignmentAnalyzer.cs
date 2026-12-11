using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128359: Reports a reassignment of a private disposable field when nothing in the method
///     releases the previous value.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DisposePreviousBeforeReassignmentAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128359";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Dispose previous value before reassignment",
        "Dispose the previous value before this assignment, because nothing else releases it",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "Assigning a new disposable value to a field that holds a created value drops the only " +
        "reference to the old value, which can leak the resource.");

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
            if (Symbols.Create(start.Compilation) is not { } symbols)
            {
                return;
            }
            start.RegisterSymbolStartAction(
                symbolStart =>
                {
                    if ((INamedTypeSymbol)symbolStart.Symbol is not { TypeKind: TypeKind.Class } type)
                    {
                        return;
                    }
                    var state = new TypeState(type, symbols);
                    symbolStart.RegisterOperationAction(state.RecordInitializer, OperationKind.FieldInitializer);
                    symbolStart.RegisterOperationAction(state.RecordFieldReference, OperationKind.FieldReference);
                    symbolStart.RegisterSymbolEndAction(state.ReportPending);
                },
                SymbolKind.NamedType);
        });
    }

    private sealed class TypeState(INamedTypeSymbol type, Symbols symbols)
    {
        private readonly object _gate = new();

        private readonly HashSet<IFieldSymbol> _initialized = new(SymbolEqualityComparer.Default);

        private readonly HashSet<IFieldSymbol> _notOwned = new(SymbolEqualityComparer.Default);

        private readonly List<(IFieldSymbol Field, Location Location)> _pending = [];

        internal void RecordInitializer(OperationAnalysisContext context)
        {
            var initializer = (IFieldInitializerOperation)context.Operation;
            var created = symbols.IsCreation(initializer.Value);
            lock (_gate)
            {
                foreach (var field in initializer.InitializedFields)
                {
                    (created ? _initialized : _notOwned).Add(field);
                }
            }
        }

        internal void RecordFieldReference(OperationAnalysisContext context)
        {
            var reference = (IFieldReferenceOperation)context.Operation;
            var field = reference.Field;
            if (!IsReassignableField(field, reference))
            {
                return;
            }

            if (CreationAssignment(reference) is not { } assignment)
            {
                lock (_gate)
                {
                    _notOwned.Add(field);
                }
                return;
            }

            if (!symbols.IsDisposableType(field.Type)
                || !IsUnguardedReassignment(assignment, field, context.ContainingSymbol))
            {
                return;
            }

            lock (_gate)
            {
                _pending.Add((field, assignment.Syntax.GetLocation()));
            }
        }

        private bool IsReassignableField(IFieldSymbol field, IFieldReferenceOperation reference)
        {
            return SymbolEqualityComparer.Default.Equals(field.ContainingType, type)
                && field is
                {
                    IsStatic: false,
                    IsReadOnly: false,
                    IsConst: false,
                    DeclaredAccessibility: Accessibility.Private,
                }
                && !field.Type.IsValueType
                && Symbols.IsWrite(reference);
        }

        private ISimpleAssignmentOperation? CreationAssignment(IFieldReferenceOperation reference)
        {
            return reference.Parent is ISimpleAssignmentOperation assignment
                && ReferenceEquals(assignment.Target, reference)
                && Symbols.IsThis(reference.Instance)
                && symbols.IsCreation(assignment.Value)
                ? assignment
                : null;
        }

        internal void ReportPending(SymbolAnalysisContext context)
        {
            lock (_gate)
            {
                foreach (var (field, location) in _pending)
                {
                    if (_initialized.Contains(field) && !_notOwned.Contains(field))
                    {
                        context.ReportDiagnostic(Diagnostic.Create(Rule, location));
                    }
                }
            }
        }

        private bool IsUnguardedReassignment(
            ISimpleAssignmentOperation assignment,
            IFieldSymbol field,
            ISymbol containing)
        {
            if (InstanceMethod(containing) is not { } method
                || symbols.ImplementsDispose(method)
                || assignment.Parent is not IExpressionStatementOperation { Parent: IBlockOperation block }
                || block.Parent is not (null or IMethodBodyOperation))
            {
                return false;
            }

            var root = block.Parent ?? block;
            return !root.Descendants().Any(descendant => MayReleaseField(descendant, assignment, field));
        }

        private static IMethodSymbol? InstanceMethod(ISymbol containing)
        {
            if (containing is not IMethodSymbol method)
            {
                return null;
            }

            return method.MethodKind is MethodKind.Ordinary or MethodKind.PropertySet or MethodKind.PropertyGet
                && !method.IsStatic
                ? method
                : null;
        }

        private static bool MayReleaseField(
            IOperation operation,
            ISimpleAssignmentOperation assignment,
            IFieldSymbol field)
        {
            return operation switch
            {
                IFieldReferenceOperation reference => IsEarlierRead(reference, assignment, field),
                IInvocationOperation call => IsThisCallOrLocalFunction(call),
                IPropertyReferenceOperation property => Symbols.IsThis(property.Instance),
                IAnonymousFunctionOperation or ILocalFunctionOperation or ILabeledOperation => true,
                _ => false,
            };
        }

        private static bool IsEarlierRead(
            IFieldReferenceOperation reference,
            ISimpleAssignmentOperation assignment,
            IFieldSymbol field)
        {
            return !ReferenceEquals(reference, assignment.Target)
                && SymbolEqualityComparer.Default.Equals(reference.Field, field)
                && reference.Syntax.SpanStart < assignment.Syntax.SpanStart;
        }

        private static bool IsThisCallOrLocalFunction(IInvocationOperation call)
        {
            return Symbols.IsThis(call.Instance)
                || call.TargetMethod.MethodKind is MethodKind.LocalFunction;
        }
    }

    private sealed class Symbols
    {
        private readonly INamedTypeSymbol _disposable;

        private Symbols(INamedTypeSymbol disposable)
        {
            _disposable = disposable;
        }

        internal static Symbols? Create(Compilation compilation)
        {
            return compilation.GetTypeByMetadataName("System.IDisposable") is { } disposable
                ? new Symbols(disposable)
                : null;
        }

        internal bool IsDisposableType(ITypeSymbol? type)
        {
            return type is not null && !type.IsValueType && TypeSymbols.Implements(type, _disposable);
        }

        internal bool IsCreation(IOperation? value)
        {
            var current = value;
            while (current is IConversionOperation
                {
                    Conversion.IsIdentity: true,
                } or IConversionOperation
                {
                    Conversion.IsReference: true,
                })
            {
                current = ((IConversionOperation)current).Operand;
            }

            return current switch
            {
                IObjectCreationOperation creation => IsDisposableType(creation.Type),
                IInvocationOperation call => IsDisposableType(call.Type),
                _ => false,
            };
        }

        internal bool ImplementsDispose(IMethodSymbol method)
        {
            return _disposable.GetMembers("Dispose").OfType<IMethodSymbol>()
                    .FirstOrDefault(static candidate => candidate.Parameters.Length is 0) is { } contract
                && (SymbolEqualityComparer.Default.Equals(method, contract)
                    || method.ExplicitInterfaceImplementations.Any(
                        implementation => SymbolEqualityComparer.Default.Equals(implementation, contract))
                    || (string.Equals(method.Name, "Dispose", StringComparison.Ordinal)
                        && (method.Parameters.Length is 0
                            || (method is { IsStatic: false, ReturnsVoid: true, Parameters.Length: 1 }
                                && method.Parameters[0].Type.SpecialType is SpecialType.System_Boolean))));
        }

        internal static bool IsThis(IOperation? operation)
        {
            return operation is IInstanceReferenceOperation
            {
                ReferenceKind: InstanceReferenceKind.ContainingTypeInstance,
            };
        }

        internal static bool IsWrite(IOperation reference)
        {
            return reference.Parent switch
            {
                ISimpleAssignmentOperation assignment => ReferenceEquals(assignment.Target, reference),
                IArgumentOperation argument => argument.Parameter?.RefKind is RefKind.Out or RefKind.Ref,
                IIncrementOrDecrementOperation => true,
                _ => false,
            };
        }

    }
}
