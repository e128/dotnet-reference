using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Performance;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class LargeStructByValueAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128217";

    private const int MinByValueSize = 16;

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Large struct passed or returned by value",
        "Large struct '{0}' (at least {1} bytes) is passed or returned by value: {2} — {3}",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true,
        "A large struct passed or returned by value copies its fields and can spill registers. " +
        "Pass it by 'in', use a reference type, or return by reference.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterCompilationStartAction(static startContext =>
        {
            var inlineArray = startContext.Compilation.GetTypeByMetadataName(
                "System.Runtime.CompilerServices.InlineArrayAttribute");

            startContext.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeParameter(nodeContext, inlineArray),
                SyntaxKind.Parameter);
            startContext.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeReturn(nodeContext, inlineArray),
                SyntaxKind.MethodDeclaration);
        });
    }

    private static void AnalyzeParameter(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol? inlineArray)
    {
        var parameter = (ParameterSyntax)context.Node;
        if (parameter.Type is null || HasByReferenceModifier(parameter))
        {
            return;
        }

        var type = context.SemanticModel.GetTypeInfo(parameter.Type, context.CancellationToken).Type;
        if (type is null || IsNullable(type) || LargeStructSize.GetMeasurableStruct(type) is not { } named)
        {
            return;
        }

        var size = LargeStructSize.GetSize(named, inlineArray);
        if (size < MinByValueSize || !IsFlaggedOwner(parameter, context))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            parameter.GetLocation(),
            named.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
            size,
            $"parameter '{parameter.Identifier.ValueText}'",
            "use 'in', a reference type, or a reference return"));
    }

    private static bool IsNullable(ITypeSymbol type)
    {
        return type.OriginalDefinition.SpecialType is SpecialType.System_Nullable_T;
    }

    private static void AnalyzeReturn(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol? inlineArray)
    {
        var method = (MethodDeclarationSyntax)context.Node;
        if (method.ReturnType is RefTypeSyntax
            || !IsFlaggedOwner(method, context))
        {
            return;
        }

        var type = context.SemanticModel.GetTypeInfo(method.ReturnType, context.CancellationToken).Type;
        if (type is null
            || type.SpecialType is SpecialType.System_Void
            || LargeStructSize.GetMeasurableStruct(type) is not { } named)
        {
            return;
        }

        var size = LargeStructSize.GetSize(named, inlineArray);
        if (size < MinByValueSize
            || (!LargeStructSize.IsKnownMetadataType(named) && !IsHotReturnHelper(method))
            || !ReturnsExistingStorage(method, context))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            method.ReturnType.GetLocation(),
            named.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
            size,
            "return value",
            "use a reference type or a reference return"));
    }

    private static bool ReturnsExistingStorage(MethodDeclarationSyntax method, SyntaxNodeAnalysisContext context)
    {
        if (method.ExpressionBody is { } expressionBody)
        {
            return ClassifyReturnExpression(expressionBody.Expression, context) is ReturnKind.Storage;
        }

        if (method.Body is not { Statements.Count: 1 } body)
        {
            return false;
        }

        var statement = body.Statements[0];
        if (statement is ReturnStatementSyntax { Expression: { } returned })
        {
            return ClassifyReturnExpression(returned, context) is ReturnKind.Storage;
        }

        var returnExpressions = statement
            .DescendantNodes(static node => node is not (LocalFunctionStatementSyntax or AnonymousFunctionExpressionSyntax))
            .OfType<ReturnStatementSyntax>();
        var hasReturnValue = false;

        foreach (var returnStatement in returnExpressions)
        {
            if (returnStatement.Expression is not { } expression
                || ClassifyReturnExpression(expression, context) is not ReturnKind.Storage)
            {
                return false;
            }

            hasReturnValue = true;
        }

        return hasReturnValue;
    }

    private static ReturnKind ClassifyReturnExpression(ExpressionSyntax expression, SyntaxNodeAnalysisContext context)
    {
        return ClassifyReturnOperation(context.SemanticModel.GetOperation(expression, context.CancellationToken));
    }

    private static ReturnKind ClassifyReturnOperation(IOperation? operation)
    {
        if (operation is null)
        {
            return ReturnKind.Fresh;
        }

        var pending = new Stack<IOperation>();
        pending.Push(operation);
        var result = ReturnKind.NoValue;

        while (pending.Count > 0)
        {
            result = CombineReturnKinds(result, ClassifyOperation(pending, pending.Pop()));

            if (result is ReturnKind.Fresh)
            {
                return ReturnKind.Fresh;
            }
        }

        return result;
    }

    private static ReturnKind ClassifyOperation(Stack<IOperation> pending, IOperation operation)
    {
        switch (operation)
        {
            case IConversionOperation { IsImplicit: true } conversion:
                if (conversion.Operand is { } operand)
                {
                    pending.Push(operand);
                    return ReturnKind.NoValue;
                }

                return ReturnKind.Fresh;
            case IThrowOperation:
                return ReturnKind.NoValue;
            case IConditionalOperation conditional:
                if (conditional.WhenTrue is { } whenTrue && conditional.WhenFalse is { } whenFalse)
                {
                    pending.Push(whenTrue);
                    pending.Push(whenFalse);
                    return ReturnKind.NoValue;
                }

                return ReturnKind.Fresh;
            case ICoalesceOperation coalesce:
                if (coalesce.Value is { } value && coalesce.WhenNull is { } whenNull)
                {
                    pending.Push(value);
                    pending.Push(whenNull);
                    return ReturnKind.NoValue;
                }

                return ReturnKind.Fresh;
            case ISwitchExpressionOperation switchExpression:
                foreach (var arm in switchExpression.Arms)
                {
                    if (arm.Value is not { } armValue)
                    {
                        return ReturnKind.Fresh;
                    }

                    pending.Push(armValue);
                }

                return ReturnKind.NoValue;
            default:
                return ClassifyReferenceOperation(operation);
        }
    }

    private static ReturnKind ClassifyReferenceOperation(IOperation operation)
    {
        return operation switch
        {
            IFieldReferenceOperation { Field.IsConst: false } => ReturnKind.Storage,
            IArrayElementReferenceOperation => ReturnKind.Storage,
            IPropertyReferenceOperation property when IsRefReturn(property.Property) => ReturnKind.Storage,
            IInvocationOperation invocation when IsRefReturn(invocation.TargetMethod) => ReturnKind.Storage,
            IParameterReferenceOperation { Parameter.RefKind: not RefKind.None } => ReturnKind.Storage,
            _ => ReturnKind.Fresh,
        };
    }

    private static bool IsRefReturn(IPropertySymbol property)
    {
        return property.ReturnsByRef || property.ReturnsByRefReadonly;
    }

    private static bool IsRefReturn(IMethodSymbol method)
    {
        return method.ReturnsByRef || method.ReturnsByRefReadonly;
    }

    private static ReturnKind CombineReturnKinds(ReturnKind first, ReturnKind second)
    {
        if (first is ReturnKind.Fresh || second is ReturnKind.Fresh)
        {
            return ReturnKind.Fresh;
        }

        if (first is ReturnKind.Storage || second is ReturnKind.Storage)
        {
            return ReturnKind.Storage;
        }

        return ReturnKind.NoValue;
    }

    private static bool IsHotReturnHelper(MethodDeclarationSyntax method)
    {
        return method.ExpressionBody is not null
               || method.Body is { Statements.Count: 1 };
    }

    private static bool HasByReferenceModifier(ParameterSyntax parameter)
    {
        foreach (var modifier in parameter.Modifiers)
        {
            if (modifier.IsKind(SyntaxKind.InKeyword)
                || modifier.IsKind(SyntaxKind.RefKeyword)
                || modifier.IsKind(SyntaxKind.OutKeyword)
                || modifier.IsKind(SyntaxKind.ParamsKeyword)
                || modifier.IsKind(SyntaxKind.ThisKeyword))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsFlaggedOwner(ParameterSyntax parameter, SyntaxNodeAnalysisContext context)
    {
        return parameter.Parent?.Parent is BaseMethodDeclarationSyntax owner
               && IsFlaggedOwner(owner, context);
    }

    private static bool IsFlaggedOwner(BaseMethodDeclarationSyntax owner, SyntaxNodeAnalysisContext context)
    {
        if (owner is not MethodDeclarationSyntax method)
        {
            return true;
        }

        if (method.Parent is InterfaceDeclarationSyntax
            || method.Modifiers.Any(SyntaxKind.OverrideKeyword)
            || method.ExplicitInterfaceSpecifier is not null)
        {
            return false;
        }

        if (method.Modifiers.Any(SyntaxKind.AsyncKeyword) || ContainsYield(method))
        {
            return false;
        }

        var symbol = context.SemanticModel.GetDeclaredSymbol(method, context.CancellationToken);
        return symbol is not IMethodSymbol methodSymbol || !InterfaceMembers.ImplementsMember(methodSymbol);
    }

    private static bool ContainsYield(MethodDeclarationSyntax method)
    {
        var nodes = method.DescendantNodes(
            static node => node is not (LocalFunctionStatementSyntax or AnonymousFunctionExpressionSyntax));

        foreach (var node in nodes)
        {
            if (node is YieldStatementSyntax)
            {
                return true;
            }
        }

        return false;
    }

    private enum ReturnKind
    {
        NoValue = 0,
        Storage = 1,
        Fresh = 2,
    }
}
