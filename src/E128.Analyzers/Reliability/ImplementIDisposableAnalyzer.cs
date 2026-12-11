using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128351: Reports an owned disposable field or property on a class without
///     <c lang="csharp">IDisposable</c>.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ImplementIDisposableAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128351";
    private const string DisposableTypeName = "System.IDisposable";

    private const string AsyncDisposableTypeName = "System.IAsyncDisposable";

    private const string FileTypeName = "System.IO.File";

    private static readonly ImmutableHashSet<string> FileFactoryNames = ImmutableHashSet.Create(
        StringComparer.Ordinal, "Open", "OpenRead", "OpenWrite", "OpenText", "Create", "CreateText", "AppendText");

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Type with a disposable field should implement IDisposable",
        "Implement IDisposable on the type, because it creates this disposable member and nothing releases it",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "A class that creates a disposable value and stores it in an instance field or property owns that value. Implement IDisposable and dispose the member.");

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
            || type.TypeKind is not TypeKind.Class
            || DisposableTypes.IsDisposable(type, disposable, asyncDisposable))
        {
            return;
        }

        var state = new TypeState(type, disposable, asyncDisposable, file);
        context.RegisterOperationBlockAction(state.RecordFactory);
        context.RegisterOperationAction(
            state.AnalyzeAcquisition,
            OperationKind.FieldInitializer,
            OperationKind.PropertyInitializer,
            OperationKind.SimpleAssignment);
        context.RegisterSymbolEndAction(state.ReportPending);
    }

    private sealed class TypeState(
        INamedTypeSymbol type,
        INamedTypeSymbol? disposable,
        INamedTypeSymbol? asyncDisposable,
        INamedTypeSymbol? file)
    {
        private readonly object _gate = new();

        private readonly HashSet<IMethodSymbol> _freshFactories = new(SymbolEqualityComparer.Default);

        private readonly List<(IMethodSymbol Factory, Location Location)> _pending = [];

        internal void RecordFactory(OperationBlockAnalysisContext context)
        {
            if (context.OwningSymbol is not IMethodSymbol { IsStatic: true, MethodKind: MethodKind.Ordinary } factory)
            {
                return;
            }

            foreach (var root in context.OperationBlocks)
            {
                var body = root is IMethodBodyOperation method
                    ? method.BlockBody ?? method.ExpressionBody
                    : root as IBlockOperation;
                if (body is { Operations.Length: 1 } block
                    && block.Operations[0] is IReturnOperation { ReturnedValue: { } returned }
                    && UnwrapConversions(returned) is IObjectCreationOperation creation
                    && IsDisposable(creation.Type))
                {
                    lock (_gate)
                    {
                        _freshFactories.Add(factory.OriginalDefinition);
                    }
                }
            }
        }

        internal void AnalyzeAcquisition(OperationAnalysisContext context)
        {
            if (context.Operation is IFieldInitializerOperation fieldInitializer)
            {
                AnalyzeFieldInitializer(context, fieldInitializer);
            }
            else if (context.Operation is IPropertyInitializerOperation propertyInitializer)
            {
                AnalyzePropertyInitializer(context, propertyInitializer);
            }
            else if (context.Operation is ISimpleAssignmentOperation assignment
                && context.ContainingSymbol is IMethodSymbol { MethodKind: MethodKind.Constructor })
            {
                AnalyzeConstructorAssignment(context, assignment);
            }
        }

        private void AnalyzeFieldInitializer(
            OperationAnalysisContext context,
            IFieldInitializerOperation initializer)
        {
            foreach (var field in initializer.InitializedFields)
            {
                Check(context, field, field.Type, initializer.Value, allowCreation: false);
            }
        }

        private void AnalyzePropertyInitializer(
            OperationAnalysisContext context,
            IPropertyInitializerOperation initializer)
        {
            foreach (var property in initializer.InitializedProperties)
            {
                if (property.SetMethod is null)
                {
                    Check(context, property, property.Type, initializer.Value, allowCreation: true);
                }
            }
        }

        private void AnalyzeConstructorAssignment(
            OperationAnalysisContext context,
            ISimpleAssignmentOperation assignment)
        {
            if (assignment.Target is IFieldReferenceOperation field && IsThis(field.Instance))
            {
                Check(context, field.Field, field.Field.Type, assignment.Value, allowCreation: false);
            }
            else if (assignment.Target is IPropertyReferenceOperation { Property.SetMethod: null } property
                && IsThis(property.Instance))
            {
                Check(context, property.Property, property.Property.Type, assignment.Value, allowCreation: true);
            }
        }

        internal void ReportPending(SymbolAnalysisContext context)
        {
            lock (_gate)
            {
                foreach (var (factory, location) in _pending)
                {
                    if (_freshFactories.Contains(factory))
                    {
                        context.ReportDiagnostic(Diagnostic.Create(Rule, location));
                    }
                }
            }
        }

        private void Check(
            OperationAnalysisContext context,
            ISymbol member,
            ITypeSymbol memberType,
            IOperation value,
            bool allowCreation)
        {
            if (member.IsStatic
                || !SymbolEqualityComparer.Default.Equals(member.ContainingType, type)
                || !IsDisposable(memberType))
            {
                return;
            }

            var acquisition = UnwrapConversions(value);
            if (!IsDisposable(acquisition.Type))
            {
                return;
            }

            if (IsDirectAcquisition(acquisition, allowCreation))
            {
                context.ReportDiagnostic(Diagnostic.Create(Rule, value.Syntax.GetLocation()));
                return;
            }

            RecordPendingFactory(acquisition, value);
        }

        private void RecordPendingFactory(IOperation acquisition, IOperation value)
        {
            if (acquisition is not IInvocationOperation { TargetMethod: { IsStatic: true, MethodKind: MethodKind.Ordinary } factory }
                || !SymbolEqualityComparer.Default.Equals(factory.ContainingType, type))
            {
                return;
            }

            lock (_gate)
            {
                _pending.Add((factory.OriginalDefinition, value.Syntax.GetLocation()));
            }
        }

        private bool IsDirectAcquisition(IOperation acquisition, bool allowCreation)
        {
            return (allowCreation && acquisition is IObjectCreationOperation)
                || (acquisition is IInvocationOperation framework && IsFileFactory(framework.TargetMethod));
        }

        private bool IsDisposable(ITypeSymbol? candidate)
        {
            return candidate is not null && DisposableTypes.IsDisposable(candidate, disposable, asyncDisposable);
        }

        private bool IsFileFactory(IMethodSymbol method)
        {
            return file is not null
                && SymbolEqualityComparer.Default.Equals(method.ContainingType, file)
                && FileFactoryNames.Contains(method.Name);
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
                    ReferenceKind: InstanceReferenceKind.ContainingTypeInstance
                };
        }
    }
}
