using System;
using System.Collections.Immutable;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Reliability;

public sealed partial class CaptiveDependencyAnalyzer
{
    /// <summary>
    ///     Tracks the built-in scoped registration of <c lang="csharp">IOptionsSnapshot&lt;T&gt;</c>.
    ///     <c lang="csharp">AddOptions</c> registers the snapshot as scoped, so a singleton that takes it
    ///     captures the first scope. A compilation that registers the snapshot service type itself, through
    ///     a generic registration or a <c lang="csharp">typeof</c> service type argument, overrides that
    ///     lifetime, and the snapshot check turns off for the whole compilation.
    /// </summary>
    private sealed class OptionsSnapshotRegistration
    {
        private static readonly ImmutableHashSet<string> DescriptorFactoryNames = ImmutableHashSet.Create(
            StringComparer.Ordinal,
            "Replace",
            "Describe",
            "Singleton",
            "Scoped",
            "Transient");

        private readonly ImmutableArray<INamedTypeSymbol> _snapshotTypes;

        private int _overridden;

        internal OptionsSnapshotRegistration(ImmutableArray<INamedTypeSymbol> snapshotTypes)
        {
            _snapshotTypes = snapshotTypes;
        }

        internal bool IsAvailable => !_snapshotTypes.IsEmpty;

        internal bool IsBuiltInScoped => IsAvailable && Volatile.Read(ref _overridden) is 0;

        internal void ReadTypeOf(SyntaxNodeAnalysisContext context)
        {
            var typeOf = (TypeOfExpressionSyntax)context.Node;
            if (context.SemanticModel.GetOperation(typeOf, context.CancellationToken)?.Parent
                    is not IArgumentOperation { Parameter: { } parameter } argument
                || !IsServiceTypeParameter(parameter))
            {
                return;
            }

            var method = argument.Parent switch
            {
                IInvocationOperation invocation => invocation.TargetMethod,
                IObjectCreationOperation creation => creation.Constructor,
                _ => null,
            };
            if (!IsTypeOfRegistration(method))
            {
                return;
            }

            MarkWhenSnapshot(context.SemanticModel.GetTypeInfo(typeOf.Type, context.CancellationToken).Type);
        }

        private static bool IsServiceTypeParameter(IParameterSymbol parameter)
        {
            return string.Equals(parameter.Name, "serviceType", StringComparison.Ordinal)
                   || string.Equals(parameter.Name, "service", StringComparison.Ordinal);
        }

        private static bool IsTypeOfRegistration(IMethodSymbol? method)
        {
            return method is not null
                   && Namespaces.Equals(method.ContainingNamespace, "Microsoft.Extensions.DependencyInjection")
                   && (method.MethodKind is MethodKind.Constructor
                       ? string.Equals(method.ContainingType.Name, "ServiceDescriptor", StringComparison.Ordinal)
                       : IsRegistrationName(method.Name));
        }

        internal void ReadRegistration(SyntaxNodeAnalysisContext context, SimpleNameSyntax name, string methodName)
        {
            if (!IsAvailable
                || name is not GenericNameSyntax generic
                || !IsRegistrationName(methodName))
            {
                return;
            }

            MarkWhenSnapshot(context.SemanticModel.GetTypeInfo(
                generic.TypeArgumentList.Arguments[0],
                context.CancellationToken).Type);
        }

        /// <summary>
        ///     Returns the snapshot parameter name when the implementation has exactly one public
        ///     constructor and that constructor takes <c lang="csharp">IOptionsSnapshot&lt;T&gt;</c>.
        /// </summary>
        internal string? FindDependency(INamedTypeSymbol implementation)
        {
            IMethodSymbol? publicConstructor = null;

            foreach (var constructor in implementation.InstanceConstructors)
            {
                if (constructor.DeclaredAccessibility is not Accessibility.Public)
                {
                    continue;
                }

                if (publicConstructor is not null)
                {
                    return null;
                }

                publicConstructor = constructor;
            }

            if (publicConstructor is null)
            {
                return null;
            }

            foreach (var parameter in publicConstructor.Parameters)
            {
                if (MetadataTypes.ContainsOriginalDefinition(_snapshotTypes, parameter.Type))
                {
                    return parameter.Type.Name;
                }
            }

            return null;
        }

        private static bool IsRegistrationName(string methodName)
        {
            return methodName.StartsWith("Add", StringComparison.Ordinal)
                   || methodName.StartsWith("TryAdd", StringComparison.Ordinal)
                   || methodName.StartsWith("Keyed", StringComparison.Ordinal)
                   || DescriptorFactoryNames.Contains(methodName);
        }

        private void MarkWhenSnapshot(ITypeSymbol? type)
        {
            if (!MetadataTypes.ContainsOriginalDefinition(_snapshotTypes, type))
            {
                return;
            }

            _ = Interlocked.Exchange(ref _overridden, 1);
        }
    }

    /// <summary>
    ///     The scope accessors compare by symbol when the compilation references the type. The name
    ///     set stays as a fallback for a compilation that omits the reference.
    /// </summary>
    private sealed class ScopeAccessorTypes
    {
        private static readonly ImmutableArray<string> MetadataNames =
        [
            "System.IServiceProvider",
            "Microsoft.Extensions.DependencyInjection.IServiceScopeFactory",
            "Microsoft.Extensions.DependencyInjection.IServiceScope"
        ];

        private readonly ImmutableArray<INamedTypeSymbol> _types;

        private ScopeAccessorTypes(ImmutableArray<INamedTypeSymbol> types)
        {
            _types = types;
        }

        internal static ScopeAccessorTypes Resolve(Compilation compilation)
        {
            var builder = ImmutableArray.CreateBuilder<INamedTypeSymbol>();

            foreach (var metadataName in MetadataNames)
            {
                if (compilation.GetTypeByMetadataName(metadataName) is { } type)
                {
                    builder.Add(type);
                }
            }

            return new ScopeAccessorTypes(builder.ToImmutable());
        }

        internal bool Contains(ITypeSymbol type)
        {
            foreach (var accessorType in _types)
            {
                if (SymbolEqualityComparer.Default.Equals(accessorType, type))
                {
                    return true;
                }
            }

            return ScopeAccessorNames.Contains(type.Name);
        }
    }
}
