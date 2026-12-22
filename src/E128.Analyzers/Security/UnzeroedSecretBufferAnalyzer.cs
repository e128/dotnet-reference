using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Security;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed partial class UnzeroedSecretBufferAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128381";

    private const string KeyParameter = "key";

    private const string PasswordParameter = "password";

    private const string HmacPrefix = "HMAC";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Unzeroed key and password buffers",
        "'{0}' {1}; keep the bytes in a local array and zero it with CryptographicOperations.ZeroMemory in a finally block after the last use",
        "E128-Security",
        DiagnosticSeverity.Info,
        true,
        "Zero the key or password buffer with CryptographicOperations.ZeroMemory in a finally block.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static compilationContext =>
        {
            if (!SyntaxTokenScan.ContainsAny(compilationContext.Compilation, ["GetBytes", "Pbkdf2"], compilationContext.CancellationToken)
                && !SyntaxTokenScan.ContainsPrefix(compilationContext.Compilation, "Export", compilationContext.CancellationToken))
            {
                return;
            }

            var facts = SecurityCryptoFacts.Create(compilationContext.Compilation);
            compilationContext.RegisterOperationBlockAction(context => AnalyzeBlocks(context, facts));
        });
    }

    private static void AnalyzeBlocks(OperationBlockAnalysisContext context, SecurityCryptoFacts facts)
    {
        var declarations = new List<(IVariableDeclaratorOperation Declarator, string Source)>();
        var references = new Dictionary<ILocalSymbol, List<ILocalReferenceOperation>>(SymbolEqualityComparer.Default);

        foreach (var block in context.OperationBlocks)
        {
            foreach (var operation in block.DescendantsAndSelf())
            {
                ScanOperation(context, facts, operation, declarations, references);
            }
        }

        foreach (var (declarator, source) in declarations)
        {
            if (references.TryGetValue(declarator.Symbol, out var uses))
            {
                CheckLocal(context, facts, declarator, source, uses);
            }
        }
    }

    private static void ScanOperation(
        OperationBlockAnalysisContext context,
        SecurityCryptoFacts facts,
        IOperation operation,
        List<(IVariableDeclaratorOperation Declarator, string Source)> declarations,
        Dictionary<ILocalSymbol, List<ILocalReferenceOperation>> references)
    {
        if (operation is IVariableDeclaratorOperation { Symbol.Type: IArrayTypeSymbol { Rank: 1, ElementType.SpecialType: SpecialType.System_Byte } } declarator
            && declarator.Initializer is { } initializer
            && DescribeSource(Strip(initializer.Value), facts) is { } source)
        {
            declarations.Add((declarator, source.Text));
        }
        else if (operation is ILocalReferenceOperation reference && !reference.IsDeclaration)
        {
            Add(references, reference);
        }
        else if (operation is IInvocationOperation invocation)
        {
            CheckInlineTemporary(context, facts, invocation.TargetMethod, invocation.Arguments);
        }
        else if (operation is IObjectCreationOperation { Constructor: { } constructor } creation)
        {
            CheckInlineTemporary(context, facts, constructor, creation.Arguments);
        }
    }

    private static void Add(Dictionary<ILocalSymbol, List<ILocalReferenceOperation>> references, ILocalReferenceOperation reference)
    {
        if (!references.TryGetValue(reference.Local, out var list))
        {
            list = [];
            references[reference.Local] = list;
        }

        list.Add(reference);
    }

    private static void CheckLocal(
        OperationBlockAnalysisContext context,
        SecurityCryptoFacts facts,
        IVariableDeclaratorOperation declarator,
        string source,
        List<ILocalReferenceOperation> uses)
    {
        var declaringFunction = EnclosingFunction(declarator);
        string? sink = null;

        foreach (var use in uses)
        {
            if (!ReferenceEquals(EnclosingFunction(use), declaringFunction))
            {
                return;
            }

            var kind = Classify(use, facts, out var sinkName);
            if (kind is Use.Sink)
            {
                sink ??= sinkName;
            }
            else if (kind is Use.Other)
            {
                return;
            }
        }

        if (sink is null)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            declarator.Symbol.Locations[0],
            declarator.Symbol.Name,
            "holds bytes from " + source + " and reaches " + sink + " without ever being zeroed"));
    }

    private enum Use
    {
        Neutral = 0,
        Sink = 1,
        Other = 2,
    }

    private static Use Classify(ILocalReferenceOperation reference, SecurityCryptoFacts facts, out string? sinkName)
    {
        sinkName = null;
        var current = ClimbViews(reference, facts);
        switch (current.Parent)
        {
            case IArgumentOperation { Parent: IInvocationOperation invocation } argument when ReferenceEquals(argument.Value, current):
                return IsSinkArgument(invocation.TargetMethod, argument, facts, out sinkName) ? Use.Sink : Use.Other;

            case IArgumentOperation { Parent: IObjectCreationOperation { Constructor: { } constructor } } argument when ReferenceEquals(argument.Value, current):
                return IsSinkArgument(constructor, argument, facts, out sinkName) ? Use.Sink : Use.Other;

            case IPropertyReferenceOperation { Property.Name: "Length" or "LongLength" } property when ReferenceEquals(property.Instance, current):
                return Use.Neutral;

            case IArrayElementReferenceOperation { Parent: not IAssignmentOperation } element when ReferenceEquals(element.ArrayReference, current):
                return Use.Neutral;

            case IForEachLoopOperation loop when ReferenceEquals(loop.Collection, current):
                return Use.Neutral;

            default:
                return Use.Other;
        }
    }

    private static IOperation ClimbViews(IOperation operation, SecurityCryptoFacts facts)
    {
        var current = operation;
        while (true)
        {
            switch (current.Parent)
            {
                case IConversionOperation conversion when conversion.OperatorMethod is null || IsSpanOrMemory(conversion.OperatorMethod.ContainingType, facts):
                    current = conversion;
                    continue;
                case IParenthesizedOperation parenthesized:
                    current = parenthesized;
                    continue;
                case IArgumentOperation { Parent: IInvocationOperation view } argument
                    when IsViewMethod(view.TargetMethod, facts) && ReferenceEquals(view.Arguments[0], argument):
                    current = view;
                    continue;
                default:
                    return current;
            }
        }
    }

    private static bool IsViewMethod(IMethodSymbol method, SecurityCryptoFacts facts)
    {
        return (string.Equals(method.Name, "AsSpan", StringComparison.Ordinal)
                || string.Equals(method.Name, "AsMemory", StringComparison.Ordinal))
            && facts.IsMemoryExtensions(method.ContainingType);
    }

    private static bool IsSpanOrMemory(INamedTypeSymbol? type, SecurityCryptoFacts facts)
    {
        return type is not null && (facts.IsSpan(type) || facts.IsMemory(type));
    }

    private static bool IsSinkArgument(IMethodSymbol method, IArgumentOperation argument, SecurityCryptoFacts facts, out string? sinkName)
    {
        sinkName = null;
        if ((!string.Equals(argument.Parameter?.Name, KeyParameter, StringComparison.Ordinal)
                && !string.Equals(argument.Parameter?.Name, PasswordParameter, StringComparison.Ordinal)) || !IsSink(method, facts))
        {
            return false;
        }

        sinkName = method.MethodKind is MethodKind.Constructor ? method.ContainingType.Name : method.ContainingType.Name + "." + method.Name;
        return true;
    }

    private static bool IsSink(IMethodSymbol method, SecurityCryptoFacts facts)
    {
        var type = method.ContainingType;
        if (type is null)
        {
            return false;
        }

        if (method.MethodKind is MethodKind.Constructor)
        {
            return IsHmac(type, facts) || facts.IsAuthenticatedCipher(type) || facts.IsRfc2898DeriveBytes(type);
        }

        if (!method.IsStatic)
        {
            return false;
        }

        return (IsHmac(type, facts) && string.Equals(method.Name, "HashData", StringComparison.Ordinal))
            || (facts.IsRfc2898DeriveBytes(type) && string.Equals(method.Name, "Pbkdf2", StringComparison.Ordinal));
    }

    private static bool IsHmac(INamedTypeSymbol type, SecurityCryptoFacts facts)
    {
        return facts.IsFrameworkCryptography(type) && type.Name.StartsWith(HmacPrefix, StringComparison.Ordinal);
    }

    private static void CheckInlineTemporary(
        OperationBlockAnalysisContext context,
        SecurityCryptoFacts facts,
        IMethodSymbol target,
        ImmutableArray<IArgumentOperation> arguments)
    {
        foreach (var argument in arguments)
        {
            if (!IsSinkArgument(target, argument, facts, out var sinkName)
                || DescribeSource(StripViews(argument.Value, facts), facts) is not { IsEncoding: true } source)
            {
                continue;
            }

            context.ReportDiagnostic(Diagnostic.Create(
                Rule,
                argument.Value.Syntax.GetLocation(),
                "Encoding.GetBytes",
                "of '" + source.SecretName + "' creates a temporary array for " + sinkName + " that nothing can zero"));
        }
    }

    private static IOperation StripViews(IOperation operation, SecurityCryptoFacts facts)
    {
        var current = Strip(operation);
        while (current is IInvocationOperation view && IsViewMethod(view.TargetMethod, facts) && !view.Arguments.IsEmpty)
        {
            current = Strip(view.Arguments[0].Value);
        }

        return current;
    }

    private static IOperation Strip(IOperation operation)
    {
        var current = operation;
        while (true)
        {
            switch (current)
            {
                case IConversionOperation { OperatorMethod: null } conversion:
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

    private static IOperation? EnclosingFunction(IOperation operation)
    {
        for (var parent = operation.Parent; parent is not null; parent = parent.Parent)
        {
            if (parent is IAnonymousFunctionOperation or ILocalFunctionOperation)
            {
                return parent;
            }
        }

        return null;
    }
}
