using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128360: Reports a <c lang="csharp">lock</c> on an instance field that another assembly can
///     reach: a public, protected or protected internal field whose containing types are also visible.
/// </summary>
/// <remarks>
///     An external caller can lock the same field, or hold the lock for an unrelated purpose, so a
///     lock on a reachable field does not protect the state that the lock was meant to protect. The
///     rule reports the locked expression when it is an instance field whose declared accessibility
///     and whose containing types are all visible outside the assembly. An identity cast or a
///     reference conversion keeps the same object, so the rule reads the field behind it.
///     <c lang="csharp">this</c>, <c lang="csharp">typeof(T)</c>, a local of type
///     <c lang="csharp">System.Type</c>, a property and a static field stay silent. A field of type
///     string, <c lang="csharp">System.Type</c> or a <c lang="csharp">MarshalByRefObject</c> stays
///     silent because CA2002 owns that weak-identity shape, while an array-typed field reports. A
///     protected field in a sealed type stays silent, because no other assembly can derive from that
///     type. The rule skips generated code and offers no code fix.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PublicInstanceLockAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128360";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Lock on a publicly accessible instance",
        "Lock on a private field instead of a publicly accessible field",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "Another assembly can reach the field and hold or take the same lock. Use a private field " +
        "as the lock object.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterOperationAction(Analyze, OperationKind.Lock);
    }

    private static void Analyze(OperationAnalysisContext context)
    {
        var operation = (ILockOperation)context.Operation;

        if (FindField(operation.LockedValue) is not { } field
            || field.Field.IsStatic
            || IsWeakIdentityType(field.Field.Type)
            || !IsVisibleOutsideAssembly(field.Field))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, field.Syntax.GetLocation()));
    }

    /// <summary>
    ///     A cast to a reference type keeps the same object identity, so the field behind it is still
    ///     the lock object.
    /// </summary>
    private static IFieldReferenceOperation? FindField(IOperation operation)
    {
        var current = operation;

        while (true)
        {
            switch (current)
            {
                case IFieldReferenceOperation field:
                    return field;
                case IConversionOperation conversion
                    when conversion.Conversion.IsIdentity || conversion.Conversion.IsReference:
                    current = conversion.Operand;
                    continue;
                case IParenthesizedOperation parenthesized:
                    current = parenthesized.Operand;
                    continue;
                default:
                    return null;
            }
        }
    }

    /// <summary>
    ///     CA2002 reports a lock on a string, a <c lang="csharp">System.Type</c> instance, a
    ///     <c lang="csharp">MarshalByRefObject</c> or an array of value-type elements, so this rule
    ///     leaves those field types to that rule. CA2002 does not read an array of reference-type
    ///     elements, so that shape reports here.
    /// </summary>
    private static bool IsWeakIdentityType(ITypeSymbol type)
    {
        if (type.SpecialType is SpecialType.System_String
            || TypeSymbols.IsNamed(type, "Type", "System")
            || type is IArrayTypeSymbol { ElementType.IsValueType: true })
        {
            return true;
        }

        return TypeSymbols.WalkBaseTypes(
            type,
            static current => TypeSymbols.IsNamed(current, "MarshalByRefObject", "System"));
    }

    private static bool IsVisibleOutsideAssembly(ISymbol symbol)
    {
        for (var current = symbol; current is not null and not INamespaceSymbol; current = current.ContainingSymbol)
        {
            var accessibility = current.DeclaredAccessibility;
            if (accessibility is not (Accessibility.Public or Accessibility.Protected or Accessibility.ProtectedOrInternal))
            {
                return false;
            }

            if (accessibility is Accessibility.Protected or Accessibility.ProtectedOrInternal
                && current.ContainingType is { IsSealed: true })
            {
                return false;
            }
        }

        return true;
    }
}
