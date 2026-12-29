using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Testing;

/// <summary>
///     E128364: Reports a sealed class passed to <c lang="csharp">NSubstitute.Substitute.For</c>
///     or <c lang="csharp">Substitute.ForPartsOf</c>. NSubstitute proxies a class by subclassing
///     it, so a sealed class throws <see cref="TypeLoadException" /> the first time the test runs
///     it.
/// </summary>
/// <remarks>
///     <para>
///         The rule resolves <c lang="csharp">NSubstitute.Substitute</c> by metadata name once
///         per compilation. It then matches an invocation of <c lang="csharp">For</c> or
///         <c lang="csharp">ForPartsOf</c> on that type by symbol, so a same-named type elsewhere
///         stays silent. For a generic overload it reads every type argument. For the
///         <c lang="csharp">Type[]</c> overload of <c lang="csharp">For</c> it reads every
///         <c lang="csharp">typeof(...)</c> element of the array initializer passed as the first
///         argument.
///     </para>
///     <para>
///         An interface and a non-sealed class stay silent, because NSubstitute proxies both by
///         subclassing or implementing the interface. An unresolved generic type parameter also
///         stays silent, because its sealedness is not known at the call site. The rule offers
///         no code fix, because the right dependency to substitute is a design decision.
///     </para>
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SealedClassSubstituteAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128364";

    private const string SubstituteMetadataName = "NSubstitute.Substitute";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Sealed class passed to NSubstitute",
        "NSubstitute.Substitute.{0} is given the sealed class '{1}', which cannot be proxied by subclassing. This call throws TypeLoadException at run time.",
        "E128-Testing",
        DiagnosticSeverity.Warning,
        true,
        "NSubstitute.Substitute.For and Substitute.ForPartsOf create a proxy by subclassing the requested type. A sealed class cannot be subclassed, so passing one to either method compiles but throws System.TypeLoadException the first time the test runs it. Depend on an interface, or on a non-sealed base that the production code already depends on, instead.");

    /// <inheritdoc />

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    /// <inheritdoc />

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
            var substituteTypes = MetadataTypes.Find(start.Compilation, SubstituteMetadataName);
            if (substituteTypes.IsEmpty)
            {
                return;
            }

            start.RegisterOperationAction(
                operationContext => AnalyzeInvocation(operationContext, substituteTypes),
                OperationKind.Invocation);
        });
    }

    private static void AnalyzeInvocation(
        OperationAnalysisContext context,
        ImmutableArray<INamedTypeSymbol> substituteTypes)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod;
        if (method.Name is not ("For" or "ForPartsOf")
            || !MetadataTypes.Contains(substituteTypes, method.ContainingType))
        {
            return;
        }

        if (method.IsGenericMethod)
        {
            ReportSealedTypeArguments(context, method);
        }
        else if (string.Equals(method.Name, "For", StringComparison.Ordinal))
        {
            ReportSealedArrayElements(context, invocation);
        }
    }

    private static void ReportSealedTypeArguments(OperationAnalysisContext context, IMethodSymbol method)
    {
        foreach (var typeArgument in method.TypeArguments)
        {
            if (IsSealedClass(typeArgument))
            {
                Report(context, method.Name, typeArgument.Name);
            }
        }
    }

    private static void ReportSealedArrayElements(
        OperationAnalysisContext context,
        IInvocationOperation invocation)
    {
        if (invocation.Arguments.IsDefaultOrEmpty
            || invocation.Arguments[0].Value is not IArrayCreationOperation { Initializer: { } initializer })
        {
            return;
        }

        foreach (var element in initializer.ElementValues)
        {
            if (element is ITypeOfOperation typeOf && IsSealedClass(typeOf.TypeOperand))
            {
                Report(context, "For", typeOf.TypeOperand.Name);
            }
        }
    }

    private static bool IsSealedClass(ITypeSymbol type)
    {
        return type is { TypeKind: TypeKind.Class, IsSealed: true };
    }

    private static void Report(OperationAnalysisContext context, string method, string sealedTypeName)
    {
        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            context.Operation.Syntax.GetLocation(),
            method,
            sealedTypeName));
    }
}
