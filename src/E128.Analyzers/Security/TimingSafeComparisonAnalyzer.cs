using System;
using System.Collections.Immutable;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Security;

/// <summary>
///     E128157: Reports a comparison of a secret-derived value that runs in variable time.
///     <c lang="csharp">SequenceEqual</c> over a byte array or a span, and a string
///     <c lang="csharp">==</c>, <c lang="csharp">!=</c>, or <c lang="csharp">Equals</c> over an
///     authentication tag or a signature, leak the matching prefix length through their running time.
/// </summary>
/// <remarks>
///     The rule reads a value produced by an HMAC member, or a local or field whose name marks it
///     as a tag, MAC, or signature. A plain content hash stays silent, because a hash compare is not
///     a forgery check. The equality operator on a span compares the address and the length in
///     constant time, so the rule does not read that shape. A field initializer in another syntax
///     tree is a known false negative. RS1030 forbids <c lang="csharp">Compilation.GetSemanticModel</c> inside an
///     analyzer, so only a declarator in the current tree can be inspected.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TimingSafeComparisonAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128157";

    private const int MaxDepth = 3;
    private const int StaticEqualsArgumentCount = 2;
    private const int MinCompoundWordCount = 2;

    private static readonly ImmutableHashSet<string> SecretNameWords = ImmutableHashSet.Create(
        StringComparer.OrdinalIgnoreCase,
        "Mac",
        "Hmac",
        "Tag",
        "Signature");

    private static readonly ImmutableHashSet<string> WeakNameWords = ImmutableHashSet.Create(
        StringComparer.OrdinalIgnoreCase,
        "token",
        "digest",
        "expected",
        "computed",
        "hash");

    private static readonly ImmutableHashSet<string> CompoundPrefixes = ImmutableHashSet.Create(
        StringComparer.OrdinalIgnoreCase,
        "Computed",
        "Expected",
        "Received",
        "Provided",
        "Actual",
        "Auth",
        "Calculated",
        "Supplied",
        "Stored",
        "Given");

    private static readonly ImmutableHashSet<string> ConvertEncoderMethods = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "ToHexString",
        "ToHexStringLower",
        "ToBase64String");

    private static readonly ImmutableHashSet<string> IncrementalHashReaders = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "GetCurrentHash",
        "GetHashAndReset",
        "TryGetCurrentHash",
        "TryGetHashAndReset");

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Fixed-time comparison of a secret-derived value",
        "Compare '{0}' in fixed time",
        "E128-Security",
        DiagnosticSeverity.Warning,
        true,
        "An equality test on an authentication tag or a signature returns as soon as two values " +
        "differ. The running time then leaks the length of the matching prefix, which allows an " +
        "attacker to forge a valid value one byte at a time. Use " +
        "CryptographicOperations.FixedTimeEquals.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeStringOperator, SyntaxKind.EqualsExpression);
        context.RegisterSyntaxNodeAction(AnalyzeStringOperator, SyntaxKind.NotEqualsExpression);
        context.RegisterSyntaxNodeAction(AnalyzeInvocation, SyntaxKind.InvocationExpression);
    }

    private static void AnalyzeStringOperator(SyntaxNodeAnalysisContext context)
    {
        var binary = (BinaryExpressionSyntax)context.Node;

        if (!IsSecretStringComparison(binary.Left, binary.Right, context.SemanticModel, context.CancellationToken)
            && !IsSecretCompareOrdinalResult(binary.Left, binary.Right, context.SemanticModel, context.CancellationToken))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, binary.GetLocation(), binary.ToString()));
    }

    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        var model = context.SemanticModel;
        var cancellationToken = context.CancellationToken;

        var reported = InvocationNames.GetName(invocation) switch
        {
            "SequenceEqual" => IsSecretSequenceEqual(invocation, model, cancellationToken),
            "Equals" => IsSecretStringEquals(invocation, model, cancellationToken)
                        || IsSecretComparerEquals(invocation, model, cancellationToken),
            _ => false
        };

        if (!reported)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.GetLocation(), invocation.ToString()));
    }

    private static bool IsSecretSequenceEqual(
        InvocationExpressionSyntax invocation,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        if (!TryGetSequenceEqualOperands(invocation, model, cancellationToken, out var left, out var right))
        {
            return false;
        }

        var byteSequence = IsByteSequence(left, model, cancellationToken)
                           && IsByteSequence(right, model, cancellationToken);
        var charSequence = IsCharSequence(left, model, cancellationToken)
                           && IsCharSequence(right, model, cancellationToken);

        if (!byteSequence && !charSequence)
        {
            return false;
        }

        return IsSecretSequenceOperand(left, model, allowBareTag: byteSequence, cancellationToken)
               || IsSecretSequenceOperand(right, model, allowBareTag: byteSequence, cancellationToken);
    }

    /// <summary>
    ///     Reads the two operands of the extension form <c lang="csharp">a.SequenceEqual(b)</c> and of
    ///     the static form <c lang="csharp">MemoryExtensions.SequenceEqual(a, b)</c>.
    /// </summary>
    private static bool TryGetSequenceEqualOperands(
        InvocationExpressionSyntax invocation,
        SemanticModel model,
        CancellationToken cancellationToken,
        out ExpressionSyntax left,
        out ExpressionSyntax right)
    {
        var arguments = invocation.ArgumentList.Arguments;
        left = invocation;
        right = invocation;

        if (arguments.Count is 1 && invocation.Expression is MemberAccessExpressionSyntax memberAccess)
        {
            left = memberAccess.Expression;
            right = arguments[0].Expression;

            return true;
        }

        if (arguments.Count is not StaticEqualsArgumentCount || !IsStaticSequenceEqual(invocation, model, cancellationToken))
        {
            return false;
        }

        left = arguments[0].Expression;
        right = arguments[1].Expression;

        return true;
    }

    private static bool IsStaticSequenceEqual(
        InvocationExpressionSyntax invocation,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        if (model.GetSymbolInfo(invocation, cancellationToken).Symbol is not IMethodSymbol { IsStatic: true } method)
        {
            return false;
        }

        var typeName = method.ContainingType.ToDisplayString();

        return string.Equals(typeName, "System.Linq.Enumerable", StringComparison.Ordinal)
               || string.Equals(typeName, "System.MemoryExtensions", StringComparison.Ordinal);
    }

    private static bool IsSecretStringEquals(
        InvocationExpressionSyntax invocation,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        if (model.GetSymbolInfo(invocation, cancellationToken).Symbol is not IMethodSymbol method
            || method.ContainingType.SpecialType is not (SpecialType.System_String or SpecialType.System_Object))
        {
            return false;
        }

        var arguments = invocation.ArgumentList.Arguments;

        return method.IsStatic
            ? arguments.Count >= 2
              && IsSecretStringComparison(
                  arguments[0].Expression, arguments[1].Expression, model, cancellationToken)
            : arguments.Count >= 1
              && invocation.Expression is MemberAccessExpressionSyntax memberAccess
              && IsSecretStringComparison(
                  memberAccess.Expression, arguments[0].Expression, model, cancellationToken);
    }

    /// <summary>
    ///     Returns true for <c lang="csharp">string.CompareOrdinal(a, b) == 0</c> (or
    ///     <c lang="csharp">!= 0</c>, with either operand order) when the comparison looks like a
    ///     forgery check. <c lang="csharp">CompareOrdinal</c> walks the same way <c lang="csharp">==</c>
    ///     does, so it leaks the matching prefix length.
    /// </summary>
    private static bool IsSecretCompareOrdinalResult(
        ExpressionSyntax left,
        ExpressionSyntax right,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        if (IsZeroConstant(left, model, cancellationToken)
            && TryGetCompareOrdinalArguments(right, model, cancellationToken, out var leftArgument, out var rightArgument))
        {
            return IsSecretStringComparison(leftArgument, rightArgument, model, cancellationToken);
        }

        return IsZeroConstant(right, model, cancellationToken)
               && TryGetCompareOrdinalArguments(left, model, cancellationToken, out leftArgument, out rightArgument)
               && IsSecretStringComparison(leftArgument, rightArgument, model, cancellationToken);
    }

    private static bool IsZeroConstant(
        ExpressionSyntax expression,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        return model.GetConstantValue(expression, cancellationToken) is { HasValue: true, Value: 0 };
    }

    private static bool TryGetCompareOrdinalArguments(
        ExpressionSyntax expression,
        SemanticModel model,
        CancellationToken cancellationToken,
        out ExpressionSyntax left,
        out ExpressionSyntax right)
    {
        left = expression;
        right = expression;

        if (UnwrapComparisonOperand(expression) is not InvocationExpressionSyntax invocation
            || invocation.ArgumentList.Arguments.Count is not StaticEqualsArgumentCount
            || model.GetSymbolInfo(invocation, cancellationToken).Symbol is not IMethodSymbol
            {
                IsStatic: true,
                Name: "CompareOrdinal",
                ContainingType.SpecialType: SpecialType.System_String
            })
        {
            return false;
        }

        left = invocation.ArgumentList.Arguments[0].Expression;
        right = invocation.ArgumentList.Arguments[1].Expression;
        return true;
    }

    /// <summary>
    ///     Returns true for an instance <c lang="csharp">Equals</c> call on a framework
    ///     <c lang="csharp">StringComparer</c>, such as
    ///     <c lang="csharp">StringComparer.Ordinal.Equals(a, b)</c>. Every built-in comparer runs its
    ///     string comparison in content-dependent time.
    /// </summary>
    private static bool IsSecretComparerEquals(
        InvocationExpressionSyntax invocation,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        if (invocation.ArgumentList.Arguments.Count is not StaticEqualsArgumentCount
            || model.GetSymbolInfo(invocation, cancellationToken).Symbol is not IMethodSymbol method
            || method.IsStatic
            || !IsStringComparer(method.ContainingType))
        {
            return false;
        }

        return IsSecretStringComparison(
            invocation.ArgumentList.Arguments[0].Expression,
            invocation.ArgumentList.Arguments[1].Expression,
            model,
            cancellationToken);
    }

    private static bool IsStringComparer(INamedTypeSymbol? type)
    {
        return TypeSymbols.WalkBaseTypes(
            type,
            static current => string.Equals(current.Name, "StringComparer", StringComparison.Ordinal)
                              && string.Equals(
                                  current.ContainingNamespace?.ToDisplayString(),
                                  "System",
                                  StringComparison.Ordinal));
    }

    /// <summary>
    ///     Returns true when both operands are strings, neither is a constant, and at least one
    ///     secret signal exists. A comparison with a constant is a lookup, not a forgery check.
    /// </summary>
    private static bool IsSecretStringComparison(
        ExpressionSyntax left,
        ExpressionSyntax right,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        if (!IsString(left, model, cancellationToken)
            || !IsString(right, model, cancellationToken)
            || model.GetConstantValue(left, cancellationToken).HasValue
            || model.GetConstantValue(right, cancellationToken).HasValue)
        {
            return false;
        }

        if (IsSecretDerived(left, model, depth: 0, cancellationToken)
            || IsSecretDerived(right, model, depth: 0, cancellationToken))
        {
            return true;
        }

        var leftWeak = GetWeakWord(left, model, cancellationToken);
        var rightWeak = GetWeakWord(right, model, cancellationToken);

        return leftWeak is not null
               && rightWeak is not null
               && (!string.Equals(leftWeak, "hash", StringComparison.OrdinalIgnoreCase)
                   || !string.Equals(rightWeak, "hash", StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsString(
        ExpressionSyntax expression,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        return model.GetTypeInfo(expression, cancellationToken).Type?.SpecialType is SpecialType.System_String;
    }

    private static string? GetWeakWord(
        ExpressionSyntax expression,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        var symbol = model.GetSymbolInfo(UnwrapComparisonOperand(expression), cancellationToken).Symbol;

        if (symbol is null)
        {
            return null;
        }

        var words = WordSplitter.Split(symbol.Name, "_.");
        var endsWithHash = words.Count > 0
                           && string.Equals(words[words.Count - 1], "hash", StringComparison.OrdinalIgnoreCase);
        string? hashOnly = null;

        foreach (var word in words)
        {
            if (!WeakNameWords.Contains(word))
            {
                continue;
            }

            if (endsWithHash && CompoundPrefixes.Contains(word))
            {
                continue;
            }

            if (!string.Equals(word, "hash", StringComparison.OrdinalIgnoreCase))
            {
                return word;
            }

            hashOnly = word;
        }

        return hashOnly;
    }

    /// <summary>
    ///     Returns true when the expression holds a byte array or a byte span, which is the value
    ///     <c lang="csharp">SequenceEqual</c> compares by content.
    /// </summary>
    private static bool IsByteSequence(
        ExpressionSyntax expression,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        return IsByteSpan(expression, model, cancellationToken)
               || model.GetTypeInfo(expression, cancellationToken).Type
                   is IArrayTypeSymbol { ElementType.SpecialType: SpecialType.System_Byte };
    }

    /// <summary>
    ///     Returns true when the expression holds a <c lang="csharp">Span&lt;byte&gt;</c> or
    ///     <c lang="csharp">ReadOnlySpan&lt;byte&gt;</c>.
    /// </summary>
    private static bool IsByteSpan(
        ExpressionSyntax expression,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        return model.GetTypeInfo(expression, cancellationToken).Type
               is INamedTypeSymbol { TypeArguments.Length: 1 } namedType
               && namedType.TypeArguments[0].SpecialType is SpecialType.System_Byte
               && IsSpanType(namedType);
    }

    /// <summary>
    ///     Returns true when the expression holds a one-dimensional <c lang="csharp">char[]</c>,
    ///     <c lang="csharp">Span&lt;char&gt;</c>, or <c lang="csharp">ReadOnlySpan&lt;char&gt;</c>.
    /// </summary>
    private static bool IsCharSequence(
        ExpressionSyntax expression,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        return model.GetTypeInfo(expression, cancellationToken).Type switch
        {
            IArrayTypeSymbol { Rank: 1, ElementType.SpecialType: SpecialType.System_Char } => true,
            INamedTypeSymbol { TypeArguments.Length: 1 } namedType
                when namedType.TypeArguments[0].SpecialType is SpecialType.System_Char
                     && IsSpanType(namedType) => true,
            _ => false
        };
    }

    private static bool IsSpanType(INamedTypeSymbol type)
    {
        return string.Equals(type.Name, "ReadOnlySpan", StringComparison.Ordinal)
               || string.Equals(type.Name, "Span", StringComparison.Ordinal);
    }

    /// <summary>
    ///     Returns true when a sequence operand looks secret. A char sequence usually views a string,
    ///     so the bare word Tag does not mark it secret on its own.
    /// </summary>
    private static bool IsSecretSequenceOperand(
        ExpressionSyntax expression,
        SemanticModel model,
        bool allowBareTag,
        CancellationToken cancellationToken)
    {
        if (!IsSecretDerived(expression, model, depth: 0, cancellationToken))
        {
            return false;
        }

        return allowBareTag || !IsBareTagName(expression, model, cancellationToken);
    }

    private static bool IsBareTagName(
        ExpressionSyntax expression,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        var value = UnwrapComparisonOperand(expression);
        var symbol = model.GetSymbolInfo(value, cancellationToken).Symbol;

        if (symbol is null || !EndsInTag(symbol.Name))
        {
            return false;
        }

        var words = WordSplitter.Split(symbol.Name, "_.");
        return words.Count < MinCompoundWordCount
               || !CompoundPrefixes.Contains(words[words.Count - MinCompoundWordCount]);
    }

    private static bool EndsInTag(string name)
    {
        var words = WordSplitter.Split(name, "_.");

        return words.Count > 0
               && string.Equals(words[words.Count - 1], "Tag", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsSecretDerived(
        ExpressionSyntax expression,
        SemanticModel model,
        int depth,
        CancellationToken cancellationToken)
    {
        if (depth > MaxDepth)
        {
            return false;
        }

        var value = UnwrapComparisonOperand(expression);
        var symbol = model.GetSymbolInfo(value, cancellationToken).Symbol;

        return (symbol is not null && HasSecretName(symbol.Name))
               || IsProducedBySecretApi(value, symbol, model, depth, cancellationToken);
    }

    private static bool IsProducedBySecretApi(
        ExpressionSyntax value,
        ISymbol? symbol,
        SemanticModel model,
        int depth,
        CancellationToken cancellationToken)
    {
        return ProducesSecret(value, model, depth, cancellationToken)
               || symbol switch
               {
                   ILocalSymbol local => InitializerProducesSecret(local, model, depth, cancellationToken),
                   IFieldSymbol field => InitializerProducesSecret(field, model, depth, cancellationToken),
                   _ => false
               };
    }

    /// <summary>
    ///     Returns true when the expression calls an HMAC member, reads the
    ///     <c lang="csharp">Hash</c> property of an HMAC, or encodes such a value as hex or base64.
    /// </summary>
    private static bool ProducesSecret(
        ExpressionSyntax expression,
        SemanticModel model,
        int depth,
        CancellationToken cancellationToken)
    {
        return UnwrapComparisonOperand(expression) switch
        {
            InvocationExpressionSyntax invocation =>
                IsSecretProducer(invocation, model, cancellationToken)
                || IsEncodedSecret(invocation, model, depth, cancellationToken),
            MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Hash" } access =>
                model.GetSymbolInfo(access, cancellationToken).Symbol is IPropertySymbol
                && IsHmacType(model.GetTypeInfo(access.Expression, cancellationToken).Type),
            _ => false
        };
    }

    /// <summary>
    ///     Removes the wrappers that do not change the value, so a parenthesized expression, a span
    ///     view, and a case change of it resolve to the same producer.
    /// </summary>
    private static ExpressionSyntax UnwrapComparisonOperand(ExpressionSyntax expression)
    {
        var current = expression;

        while (UnwrapOnce(current) is { } inner)
        {
            current = inner;
        }

        return current;
    }

    private static ExpressionSyntax? UnwrapOnce(ExpressionSyntax expression)
    {
        return expression switch
        {
            ParenthesizedExpressionSyntax parenthesized => parenthesized.Expression,
            InvocationExpressionSyntax
            {
                ArgumentList.Arguments.Count: 0,
                Expression: MemberAccessExpressionSyntax
                {
                    Name.Identifier.ValueText: "AsSpan" or "AsMemory"
                        or "ToLowerInvariant" or "ToUpperInvariant"
                } access
            } => access.Expression,
            _ => null
        };
    }

    private static bool HasSecretName(string name)
    {
        foreach (var suffix in SecretNameWords)
        {
            if (name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        foreach (var segment in WordSplitter.Split(name, "_."))
        {
            if (SecretNameWords.Contains(segment))
            {
                return true;
            }
        }

        return false;
    }

    private static bool InitializerProducesSecret(
        ISymbol symbol,
        SemanticModel model,
        int depth,
        CancellationToken cancellationToken)
    {
        foreach (var reference in symbol.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax(cancellationToken) is not VariableDeclaratorSyntax
                {
                    Initializer.Value: { } initializer
                } declarator)
            {
                continue;
            }

            var declarationModel = declarator.SyntaxTree == model.SyntaxTree
                ? model
                : null;

            if (declarationModel is not null
                && ProducesSecret(initializer, declarationModel, depth + 1, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsEncodedSecret(
        InvocationExpressionSyntax invocation,
        SemanticModel model,
        int depth,
        CancellationToken cancellationToken)
    {
        if (invocation.ArgumentList.Arguments.Count is 0
            || model.GetSymbolInfo(invocation, cancellationToken).Symbol is not IMethodSymbol method)
        {
            return false;
        }

        return IsEncoderMethod(method.ContainingType.ToDisplayString(), method.Name)
               && IsSecretDerived(
                   invocation.ArgumentList.Arguments[0].Expression, model, depth + 1, cancellationToken);
    }

    private static bool IsEncoderMethod(string typeName, string methodName)
    {
        if (string.Equals(typeName, "System.Convert", StringComparison.Ordinal))
        {
            return ConvertEncoderMethods.Contains(methodName);
        }

        return string.Equals(typeName, "System.Buffers.Text.Base64Url", StringComparison.Ordinal)
               && string.Equals(methodName, "EncodeToString", StringComparison.Ordinal);
    }

    private static bool IsSecretProducer(
        InvocationExpressionSyntax invocation,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        if (model.GetSymbolInfo(invocation, cancellationToken).Symbol is not IMethodSymbol method)
        {
            return false;
        }

        return IsHmacType(method.ContainingType)
               || (invocation.Expression is MemberAccessExpressionSyntax access
                   && (IsHmacType(model.GetTypeInfo(access.Expression, cancellationToken).Type)
                       || (string.Equals(method.ContainingType.Name, "IncrementalHash", StringComparison.Ordinal)
                           && IncrementalHashReaders.Contains(method.Name)
                           && IsHmacIncrementalHash(access.Expression, model, cancellationToken))));
    }

    private static bool IsHmacType(ITypeSymbol? type)
    {
        return TypeSymbols.WalkBaseTypes(
            type,
            static current => current.Name.StartsWith("HMAC", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Returns true when the expression is, or is initialized from, a call to
    ///     <c lang="csharp">IncrementalHash.CreateHMAC</c>.
    /// </summary>
    private static bool IsHmacIncrementalHash(
        ExpressionSyntax expression,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        var value = UnwrapComparisonOperand(expression);

        if (IsCreateHmacCall(value, model, cancellationToken))
        {
            return true;
        }

        var symbol = model.GetSymbolInfo(value, cancellationToken).Symbol;

        if (symbol is not (ILocalSymbol or IFieldSymbol))
        {
            return false;
        }

        foreach (var reference in symbol.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax(cancellationToken) is VariableDeclaratorSyntax
                {
                    Initializer.Value: { } initializer
                } declarator
                && declarator.SyntaxTree == model.SyntaxTree
                && IsCreateHmacCall(UnwrapComparisonOperand(initializer), model, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsCreateHmacCall(
        ExpressionSyntax value,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        return value is InvocationExpressionSyntax invocation
               && model.GetSymbolInfo(invocation, cancellationToken).Symbol is IMethodSymbol method
               && string.Equals(method.Name, "CreateHMAC", StringComparison.Ordinal)
               && string.Equals(method.ContainingType.Name, "IncrementalHash", StringComparison.Ordinal);
    }
}
