using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Reliability;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ArithmeticWrapsBeforeWideningAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128395";

    private const int MinimumVariables = 2;

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Unsigned or int arithmetic that wraps before widening to long",
        "'{0}' is computed in {1} arithmetic, which wraps before the result widens to long; cast an operand to long first",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "C# evaluates an addition, subtraction or multiplication in the type of its operands. Two int values or two " +
        "uint values give an int or a uint result, and an unchecked overflow wraps. Converting that wrapped result " +
        "to long afterwards cannot recover the lost bits. Cast one operand to long before the arithmetic.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(Analyze, OperationKind.Conversion);
    }

    private static void Analyze(OperationAnalysisContext context)
    {
        var conversion = (IConversionOperation)context.Operation;
        if (!IsWidenedWrappingConversion(conversion, out var root)
            || CountNonConstantOperands(root) < MinimumVariables)
        {
            return;
        }

        var kind = root.Type?.SpecialType is SpecialType.System_UInt32 ? "uint" : "int";
        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            root.Syntax.GetLocation(),
            root.Syntax.ToString(),
            kind));
    }

    private static bool IsWidenedWrappingConversion(
        IConversionOperation conversion,
        [NotNullWhen(true)] out IBinaryOperation? root)
    {
        root = Unparenthesize(conversion.Operand) as IBinaryOperation;
        return conversion.Type?.SpecialType is SpecialType.System_Int64
            && !conversion.ConstantValue.HasValue
            && conversion.Conversion.IsNumeric
            && root is not null
            && IsWrappingArithmetic(root);
    }

    private static int CountNonConstantOperands(IBinaryOperation root)
    {
        var operands = new List<IOperation>();
        Collect(root, operands);

        var variables = 0;
        foreach (var operand in operands)
        {
            if (!operand.ConstantValue.HasValue && IsInt32OrUInt32(Strip(operand).Type))
            {
                variables++;
            }
        }

        return variables;
    }

    private static bool IsWrappingArithmetic(IBinaryOperation operation)
    {
        if (operation.OperatorKind is not (BinaryOperatorKind.Add or BinaryOperatorKind.Subtract or BinaryOperatorKind.Multiply))
        {
            return false;
        }

        return !operation.IsChecked
               && !operation.IsLifted
               && operation.OperatorMethod is null
               && !operation.ConstantValue.HasValue
               && IsInt32OrUInt32(operation.Type);
    }

    private static void Collect(IOperation operation, List<IOperation> operands)
    {
        var pending = new Stack<IOperation>();
        pending.Push(operation);
        while (pending.Count > 0)
        {
            var current = pending.Pop();
            if (Unparenthesize(current) is IBinaryOperation binary && IsWrappingArithmetic(binary))
            {
                pending.Push(binary.RightOperand);
                pending.Push(binary.LeftOperand);
                continue;
            }

            operands.Add(current);
        }
    }

    private static IOperation Unparenthesize(IOperation operation)
    {
        while (operation is IParenthesizedOperation parenthesized)
        {
            operation = parenthesized.Operand;
        }

        return operation;
    }

    private static IOperation Strip(IOperation operation)
    {
        while (operation is IConversionOperation { IsImplicit: true } conversion)
        {
            operation = conversion.Operand;
        }

        return operation;
    }

    private static bool IsInt32OrUInt32(ITypeSymbol? type)
    {
        return type?.SpecialType is SpecialType.System_Int32 or SpecialType.System_UInt32;
    }
}
