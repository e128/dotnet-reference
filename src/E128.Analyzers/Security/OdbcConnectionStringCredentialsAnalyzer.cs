using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Security;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed partial class OdbcConnectionStringCredentialsAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128383";

    private const string OdbcConnectionMetadataName = "System.Data.Odbc.OdbcConnection";

    private const string NameSeparators = "_-$";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Credentials formatted into an ODBC connection string",
        "The value for '{0}' is formatted into an ODBC connection string as text; a semicolon or closing brace in it changes the string, so set it through OdbcConnectionStringBuilder",
        "E128-Security",
        DiagnosticSeverity.Warning,
        true,
        "A connection string is a list of keyword and value pairs separated by semicolons. Formatted user input can " +
        "add or change a keyword. Set each value through OdbcConnectionStringBuilder, which quotes it.");

    private static readonly ImmutableHashSet<string> CredentialKeywords = ImmutableHashSet.Create(
        StringComparer.OrdinalIgnoreCase,
        "Uid",
        "Pwd",
        "Password",
        "Passwd",
        "User",
        "UserId",
        "User Id",
        "Username",
        "User Name");

    private static readonly ImmutableHashSet<string> EscapeWords = ImmutableHashSet.Create(
        StringComparer.OrdinalIgnoreCase,
        "Escape",
        "Quote",
        "Sanitize",
        "Encode");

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
            var odbcConnection = FrameworkTypes.ResolveUnique(start.Compilation, OdbcConnectionMetadataName);
            start.RegisterOperationAction(
                operationContext => Analyze(operationContext, odbcConnection),
                OperationKind.Invocation,
                OperationKind.InterpolatedString,
                OperationKind.Binary);
        });
    }

    private static void Analyze(OperationAnalysisContext context, INamedTypeSymbol? odbcConnection)
    {
        var builder = Parse(context.Operation);
        if (builder is null)
        {
            return;
        }

        List<(IOperation Value, string Keyword)>? credentials = null;
        foreach (var hole in builder.Holes)
        {
            if (CredentialKeywordBefore(hole.Prefix) is { } keyword && !IsEscaped(hole.Value))
            {
                credentials ??= [];
                credentials.Add((hole.Value, keyword));
            }
        }

        if (credentials is null || !(builder.NamesOdbc || FlowsToOdbcConnection(context.Operation, odbcConnection)))
        {
            return;
        }

        foreach (var (value, keyword) in credentials)
        {
            context.ReportDiagnostic(Diagnostic.Create(Rule, value.Syntax.GetLocation(), keyword));
        }
    }

    private static Builder? Parse(IOperation operation)
    {
        if (operation is IInterpolatedStringOperation interpolated)
        {
            return interpolated.ConstantValue.HasValue ? null : ParseInterpolated(interpolated);
        }

        if (operation is IBinaryOperation { OperatorKind: BinaryOperatorKind.Add, Type.SpecialType: SpecialType.System_String } binary)
        {
            if (binary.ConstantValue.HasValue || IsPartOfLongerConcatenation(binary))
            {
                return null;
            }

            var concatenation = new Builder();
            AppendOperands(binary, concatenation);
            return concatenation;
        }

        return operation is IInvocationOperation invocation && IsStringFormat(invocation.TargetMethod)
            ? ParseFormat(invocation)
            : null;
    }

    private static Builder ParseInterpolated(IInterpolatedStringOperation interpolated)
    {
        var builder = new Builder();
        AppendInterpolated(interpolated, builder);
        return builder;
    }

    private static void AppendInterpolated(IInterpolatedStringOperation interpolated, Builder builder)
    {
        foreach (var part in interpolated.Parts)
        {
            if (part is IInterpolatedStringTextOperation text)
            {
                builder.AppendText(text.Text);
            }
            else if (part is IInterpolationOperation interpolation)
            {
                builder.AppendValue(interpolation.Expression);
            }
        }
    }

    private static bool IsPartOfLongerConcatenation(IBinaryOperation binary)
    {
        var parent = binary.Parent;
        while (parent is IParenthesizedOperation or IConversionOperation)
        {
            parent = parent.Parent;
        }

        return parent is IBinaryOperation { OperatorKind: BinaryOperatorKind.Add, Type.SpecialType: SpecialType.System_String };
    }

    private static bool IsStringFormat(IMethodSymbol method)
    {
        return method.IsStatic
            && method.ContainingType.SpecialType is SpecialType.System_String
            && string.Equals(method.Name, "Format", StringComparison.Ordinal);
    }

    private static Builder? ParseFormat(IInvocationOperation invocation)
    {
        string? template = null;
        var positional = new List<(int Ordinal, IOperation Value)>();
        IEnumerable<IOperation>? packed = null;

        foreach (var argument in invocation.Arguments)
        {
            if (!ReadFormatArgument(argument, ref template, positional, ref packed))
            {
                return null;
            }
        }

        var values = new List<IOperation>(positional.OrderBy(static entry => entry.Ordinal).Select(static entry => entry.Value));
        if (packed is not null)
        {
            values.AddRange(packed);
        }

        return template is null ? null : ParseTemplate(template, values);
    }

    private static bool ReadFormatArgument(
        IArgumentOperation argument,
        ref string? template,
        List<(int Ordinal, IOperation Value)> positional,
        ref IEnumerable<IOperation>? packed)
    {
        var parameter = argument.Parameter;
        if (parameter is null)
        {
            return true;
        }

        if (string.Equals(parameter.Name, "format", StringComparison.Ordinal) && parameter.Type.SpecialType is SpecialType.System_String)
        {
            template = argument.Value.ConstantValue is { HasValue: true, Value: string text } ? text : null;
            return true;
        }

        if (string.Equals(parameter.Name, "args", StringComparison.Ordinal))
        {
            packed = ArrayElements(argument.Value);
            return packed is not null;
        }

        if (!parameter.Name.StartsWith("arg", StringComparison.Ordinal))
        {
            return true;
        }

        positional.Add((parameter.Ordinal, argument.Value));
        return true;
    }

    private static IEnumerable<IOperation>? ArrayElements(IOperation operation)
    {
        return ReceiverAssignments.Strip(operation) switch
        {
            IArrayCreationOperation { Initializer: { } initializer } => initializer.ElementValues,
            ICollectionExpressionOperation collection => collection.Elements,
            _ => null,
        };
    }

    private static bool FlowsToOdbcConnection(IOperation builder, INamedTypeSymbol? odbcConnection)
    {
        if (odbcConnection is null)
        {
            return false;
        }

        var current = builder;
        while (current.Parent is IParenthesizedOperation or IConversionOperation)
        {
            current = current.Parent;
        }

        switch (current.Parent)
        {
            case IArgumentOperation { Parent: IObjectCreationOperation creation }:
                return DerivesFrom(creation.Type, odbcConnection);

            case ISimpleAssignmentOperation assignment when ReferenceEquals(ReceiverAssignments.Strip(assignment.Value), ReceiverAssignments.Strip(builder)):
                return assignment.Target switch
                {
                    IPropertyReferenceOperation { Property.Name: "ConnectionString" } property => DerivesFrom(property.Property.ContainingType, odbcConnection),
                    ILocalReferenceOperation local => LocalReachesConnection(local.Local, assignment, odbcConnection),
                    _ => false,
                };

            case IVariableInitializerOperation { Parent: IVariableDeclaratorOperation declarator }:
                return LocalReachesConnection(declarator.Symbol, builder, odbcConnection);

            default:
                return false;
        }
    }

    private static bool LocalReachesConnection(ILocalSymbol local, IOperation origin, INamedTypeSymbol odbcConnection)
    {
        var root = origin;
        while (root.Parent is not null)
        {
            root = root.Parent;
        }

        foreach (var descendant in root.Descendants())
        {
            if (descendant is ILocalReferenceOperation read
                && SymbolEqualityComparer.Default.Equals(read.Local, local)
                && ReadReachesConnection(read, odbcConnection)
                && !WrittenBefore(root, local, read))
            {
                return true;
            }
        }

        return false;
    }

    private static bool WrittenBefore(IOperation root, ILocalSymbol local, ILocalReferenceOperation read)
    {
        foreach (var descendant in root.Descendants())
        {
            if (WritesLocal(descendant, local) && descendant.Syntax.SpanStart < read.Syntax.SpanStart)
            {
                return true;
            }
        }

        return false;
    }

    private static bool WritesLocal(IOperation node, ILocalSymbol local)
    {
        return (node is IAssignmentOperation { Target: ILocalReferenceOperation target }
                && SymbolEqualityComparer.Default.Equals(target.Local, local))
            || (node is IIncrementOrDecrementOperation { Target: ILocalReferenceOperation incremented }
                && SymbolEqualityComparer.Default.Equals(incremented.Local, local))
            || (node is IArgumentOperation { Parameter.RefKind: RefKind.Ref or RefKind.Out, Value: ILocalReferenceOperation byRef }
                && SymbolEqualityComparer.Default.Equals(byRef.Local, local));
    }

    private static bool ReadReachesConnection(ILocalReferenceOperation read, INamedTypeSymbol odbcConnection)
    {
        var current = (IOperation)read;
        while (current.Parent is IParenthesizedOperation or IConversionOperation)
        {
            current = current.Parent;
        }

        return current.Parent switch
        {
            IArgumentOperation { Parent: IObjectCreationOperation creation } => DerivesFrom(creation.Type, odbcConnection),
            ISimpleAssignmentOperation { Target: IPropertyReferenceOperation { Property.Name: "ConnectionString" } property } assignment
                => ReferenceEquals(assignment.Value, current) && DerivesFrom(property.Property.ContainingType, odbcConnection),
            _ => false,
        };
    }

    private static bool DerivesFrom(ITypeSymbol? type, INamedTypeSymbol baseType)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(current, baseType))
            {
                return true;
            }
        }

        return false;
    }
}
