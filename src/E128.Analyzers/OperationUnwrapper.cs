using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers;

/// <summary>
///     Shared inward conversion strips for <see cref="IOperation" /> trees. Each method names one
///     contract: pick the method whose conversion filter matches the question.
/// </summary>
internal static class OperationUnwrapper
{
    /// <summary>
    ///     Strips every enclosing conversion, implicit or explicit, user-defined or not.
    /// </summary>
    [return: NotNullIfNotNull(nameof(operation))]
    internal static IOperation? Conversions(IOperation? operation)
    {
        while (operation is IConversionOperation conversion)
        {
            operation = conversion.Operand;
        }

        return operation;
    }

    /// <summary>
    ///     Strips every enclosing conversion that binds no user-defined operator.
    /// </summary>
    [return: NotNullIfNotNull(nameof(operation))]
    internal static IOperation? NonUserDefinedConversions(IOperation? operation)
    {
        while (operation is IConversionOperation { OperatorMethod: null } conversion)
        {
            operation = conversion.Operand;
        }

        return operation;
    }

    /// <summary>
    ///     Strips every enclosing identity or reference conversion.
    /// </summary>
    [return: NotNullIfNotNull(nameof(operation))]
    internal static IOperation? IdentityOrReferenceConversions(IOperation? operation)
    {
        while (operation is IConversionOperation { Conversion: { IsIdentity: true } or { IsReference: true } } conversion)
        {
            operation = conversion.Operand;
        }

        return operation;
    }

    /// <summary>
    ///     Strips every enclosing implicit conversion.
    /// </summary>
    [return: NotNullIfNotNull(nameof(operation))]
    internal static IOperation? ImplicitConversions(IOperation? operation)
    {
        while (operation is IConversionOperation { IsImplicit: true } conversion)
        {
            operation = conversion.Operand;
        }

        return operation;
    }

    /// <summary>
    ///     Strips every enclosing implicit conversion that binds no user-defined operator.
    /// </summary>
    [return: NotNullIfNotNull(nameof(operation))]
    internal static IOperation? ImplicitNonUserDefinedConversions(IOperation? operation)
    {
        while (operation is IConversionOperation { IsImplicit: true, OperatorMethod: null } conversion)
        {
            operation = conversion.Operand;
        }

        return operation;
    }

    /// <summary>
    ///     Walks outward from <paramref name="operation" /> and returns the first parent that is not a
    ///     conversion. Returns null at the root.
    /// </summary>
    internal static IOperation? ParentPastConversions(IOperation operation)
    {
        return OutermostConversion(operation).Parent;
    }

    /// <summary>
    ///     Walks outward through the conversions that wrap <paramref name="operation" /> and returns the
    ///     outermost one, or the operation itself when no conversion wraps it.
    /// </summary>
    internal static IOperation OutermostConversion(IOperation operation)
    {
        while (operation.Parent is IConversionOperation conversion)
        {
            operation = conversion;
        }

        return operation;
    }

    /// <summary>
    ///     Walks outward from <paramref name="operation" /> and returns the first parent that is not an
    ///     identity conversion. Returns null at the root.
    /// </summary>
    internal static IOperation? ParentPastIdentityConversions(IOperation operation)
    {
        var parent = operation.Parent;
        while (parent is IConversionOperation { Conversion.IsIdentity: true })
        {
            parent = parent.Parent;
        }

        return parent;
    }
}
