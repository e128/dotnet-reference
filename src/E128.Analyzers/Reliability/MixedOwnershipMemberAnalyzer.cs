using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128354: Reports a disposable member that receives both injected and created values.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class MixedOwnershipMemberAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128354";

    private const string DisposableTypeName = "System.IDisposable";

    private const string AsyncDisposableTypeName = "System.IAsyncDisposable";

    private const string FileTypeName = "System.IO.File";

    private static readonly ImmutableHashSet<string> FileFactoryNames = ImmutableHashSet.Create(
        StringComparer.Ordinal, "Open", "OpenRead", "OpenWrite", "OpenText", "Create", "CreateText", "AppendText");

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Member mixes injected and created ownership",
        "Store either injected or created values in this member, because mixed ownership leaves no safe way to dispose it",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "A member that holds a value the class created must be disposed by the class, and a member that holds an injected value must not. A member that holds either gives the class no safe choice.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(OnCompilationStart);
    }

    private static void OnCompilationStart(CompilationStartAnalysisContext context)
    {
        var disposable = context.Compilation.GetTypeByMetadataName(DisposableTypeName);
        var asyncDisposable = context.Compilation.GetTypeByMetadataName(AsyncDisposableTypeName);
        if (disposable is null && asyncDisposable is null)
        {
            return;
        }

        var file = context.Compilation.GetTypeByMetadataName(FileTypeName);
        context.RegisterSymbolStartAction(
            symbolStart => AnalyzeType(symbolStart, disposable, asyncDisposable, file),
            SymbolKind.NamedType);
    }

    private static void AnalyzeType(
        SymbolStartAnalysisContext context,
        INamedTypeSymbol? disposable,
        INamedTypeSymbol? asyncDisposable,
        INamedTypeSymbol? file)
    {
        if (context.Symbol is not INamedTypeSymbol type
            || type.TypeKind is not (TypeKind.Class or TypeKind.Struct))
        {
            return;
        }

        var state = new TypeState(type, disposable, asyncDisposable, file);
        context.RegisterOperationAction(
            state.RecordInitializer,
            OperationKind.FieldInitializer,
            OperationKind.PropertyInitializer);
        context.RegisterOperationAction(state.RecordAssignment, OperationKind.SimpleAssignment);
        context.RegisterSymbolEndAction(state.Report);
    }

    private sealed class TypeState(
        INamedTypeSymbol ownerType,
        INamedTypeSymbol? disposable,
        INamedTypeSymbol? asyncDisposable,
        INamedTypeSymbol? file)
    {
        private readonly object _gate = new();
        private readonly HashSet<ISymbol> _injected = new(SymbolEqualityComparer.Default);
        private readonly HashSet<ISymbol> _created = new(SymbolEqualityComparer.Default);
        private readonly HashSet<ISymbol> _settableWithCreated = new(SymbolEqualityComparer.Default);

        internal void RecordInitializer(OperationAnalysisContext context)
        {
            var members = context.Operation switch
            {
                IFieldInitializerOperation field => field.InitializedFields.Cast<ISymbol>(),
                IPropertyInitializerOperation property => property.InitializedProperties.Cast<ISymbol>(),
                _ => [],
            };
            var value = ((ISymbolInitializerOperation)context.Operation).Value;
            foreach (var member in members)
            {
                if (!IsCandidate(member))
                {
                    continue;
                }
                RecordOwnership(member, value);
                if (IsSettableFromOutside(member) && IsCreation(value))
                {
                    lock (_gate)
                    {
                        _settableWithCreated.Add(member);
                    }
                }
            }
        }

        internal void RecordAssignment(OperationAnalysisContext context)
        {
            var assignment = (ISimpleAssignmentOperation)context.Operation;
            if (context.ContainingSymbol is not IMethodSymbol { MethodKind: MethodKind.Constructor }
                || OwnMember(assignment.Target) is not { } member
                || !IsCandidate(member))
            {
                return;
            }
            RecordOwnership(member, assignment.Value);
        }

        internal void Report(SymbolAnalysisContext context)
        {
            lock (_gate)
            {
                foreach (var member in ownerType.GetMembers())
                {
                    var mixed = _injected.Contains(member) && _created.Contains(member);
                    if ((mixed || _settableWithCreated.Contains(member)) && !member.Locations.IsEmpty)
                    {
                        context.ReportDiagnostic(Diagnostic.Create(Rule, member.Locations[0]));
                    }
                }
            }
        }

        private void RecordOwnership(ISymbol member, IOperation value)
        {
            var leaves = Leaves(value).ToList();
            lock (_gate)
            {
                if (leaves.Exists(leaf => IsConstructorParameter(leaf, ownerType)))
                {
                    _injected.Add(member);
                }
                if (leaves.Exists(IsCreation))
                {
                    _created.Add(member);
                }
            }
        }

        private bool IsCandidate(ISymbol member)
        {
            return !member.IsStatic
                && SymbolEqualityComparer.Default.Equals(member.ContainingType, ownerType)
                && (member switch
                {
                    IFieldSymbol { IsConst: false, IsImplicitlyDeclared: false } field =>
                        IsDisposable(field.Type),
                    IPropertySymbol { IsIndexer: false } property =>
                        IsDisposable(property.Type) && IsAutoProperty(property),
                    _ => false,
                });
        }

        private bool IsDisposable(ITypeSymbol? candidate)
        {
            return candidate is not null
                && DisposableTypes.IsDisposable(candidate, disposable, asyncDisposable);
        }

        private bool IsCreation(IOperation value)
        {
            return UnwrapConversions(value) switch
            {
                IObjectCreationOperation { Type: { } type } => IsDisposable(type),
                IInvocationOperation call => IsFileFactory(call.TargetMethod) && IsDisposable(call.Type),
                _ => false,
            };
        }

        private bool IsFileFactory(IMethodSymbol method)
        {
            return file is not null
                && SymbolEqualityComparer.Default.Equals(method.ContainingType, file)
                && FileFactoryNames.Contains(method.Name);
        }

        private static ISymbol? OwnMember(IOperation operation)
        {
            return UnwrapConversions(operation) switch
            {
                IFieldReferenceOperation field when IsThis(field.Instance) => field.Field,
                IPropertyReferenceOperation { Arguments.Length: 0 } property when IsThis(property.Instance) =>
                    property.Property,
                _ => null,
            };
        }

        private static bool IsConstructorParameter(IOperation value, INamedTypeSymbol type)
        {
            return UnwrapConversions(value) is IParameterReferenceOperation reference
                && reference.Parameter is
                {
                    RefKind: RefKind.None,
                    ContainingSymbol: IMethodSymbol { MethodKind: MethodKind.Constructor } constructor,
                }
                && SymbolEqualityComparer.Default.Equals(constructor.ContainingType, type);
        }

        private static bool IsAutoProperty(IPropertySymbol property)
        {
            return property.ContainingType.GetMembers().Any(
                member => member is IFieldSymbol { IsImplicitlyDeclared: true } field
                    && SymbolEqualityComparer.Default.Equals(field.AssociatedSymbol, property));
        }

        private static bool IsSettableFromOutside(ISymbol member)
        {
            return member switch
            {
                IFieldSymbol field => !field.IsReadOnly && IsVisible(field.DeclaredAccessibility),
                IPropertySymbol { SetMethod: { IsInitOnly: false } setter } property =>
                    IsVisible(property.DeclaredAccessibility) && IsVisible(setter.DeclaredAccessibility),
                _ => false,
            };
        }

        private static bool IsVisible(Accessibility accessibility)
        {
            return accessibility is Accessibility.Public or Accessibility.Protected or Accessibility.Internal
                or Accessibility.ProtectedOrInternal;
        }

        private static IEnumerable<IOperation> Leaves(IOperation value)
        {
            var unwrapped = UnwrapConversions(value);
            return unwrapped switch
            {
                ICoalesceOperation coalesce => Leaves(coalesce.Value).Concat(Leaves(coalesce.WhenNull)),
                IConditionalOperation { WhenFalse: { } whenFalse, IsRef: false } conditional =>
                    conditional.Condition.ConstantValue is { HasValue: true, Value: bool condition }
                        ? Leaves(condition ? conditional.WhenTrue : whenFalse)
                        : Leaves(conditional.WhenTrue).Concat(Leaves(whenFalse)),
                _ => [unwrapped],
            };
        }

        private static IOperation UnwrapConversions(IOperation operation)
        {
            var current = operation;
            while (true)
            {
                switch (current)
                {
                    case IConversionOperation { OperatorMethod: null } conversion
                        when conversion.Conversion.IsIdentity || conversion.Conversion.IsReference:
                        current = conversion.Operand;
                        break;
                    case IParenthesizedOperation parenthesized:
                        current = parenthesized.Operand;
                        break;
                    default:
                        return current;
                }
            }
        }

        private static bool IsThis(IOperation? operation)
        {
            return operation is not null
                && UnwrapConversions(operation) is IInstanceReferenceOperation
                {
                    ReferenceKind: InstanceReferenceKind.ContainingTypeInstance,
                };
        }
    }
}
