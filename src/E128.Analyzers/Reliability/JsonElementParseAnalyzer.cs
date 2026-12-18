using System;
using System.Collections.Immutable;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128414: Reports a <c lang="csharp">JsonElement</c> built from a serializer or a
///     <c lang="csharp">JsonDocument</c> local when default options apply.
/// </summary>
/// <remarks>
///     The rule reads default options only. A behavior-changing options argument, an input type
///     without a <c lang="csharp">JsonElement.Parse</c> overload, and a document whose root element
///     escapes stay silent.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class JsonElementParseAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128414";

    private const string JsonElementMetadataName = "System.Text.Json.JsonElement";

    private const string JsonSerializerMetadataName = "System.Text.Json.JsonSerializer";

    private const string JsonSerializerOptionsMetadataName = "System.Text.Json.JsonSerializerOptions";

    private const string JsonDocumentMetadataName = "System.Text.Json.JsonDocument";

    private const string JsonDocumentOptionsMetadataName = "System.Text.Json.JsonDocumentOptions";

    private const string ReadOnlySpanMetadataName = "System.ReadOnlySpan`1";

    private const string ReadOnlyMemoryMetadataName = "System.ReadOnlyMemory`1";

    private const string DeserializeName = "Deserialize";

    private const string ParseName = "Parse";

    private const string RootElementName = "RootElement";

    private const string CloneName = "Clone";

    private const string SerializerDisplayName = "JsonSerializer.Deserialize<JsonElement>";

    private const string DocumentDisplayName = "JsonDocument.Parse with RootElement.Clone()";

    private const int MinParameterCount = 1;

    private const int MaxParameterCount = 2;

    private static readonly ImmutableArray<string> TriggerTokens = [DeserializeName, "JsonDocument"];

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "JsonElement parsed through a document or serializer",
        "Use JsonElement.Parse instead of {0}",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "JsonElement.Parse parses JSON directly into a detached JsonElement. " +
        "JsonSerializer.Deserialize<JsonElement> and a JsonDocument.Parse local that returns " +
        "RootElement.Clone() build a wrapper for the same result when default options apply. " +
        "Behavior-changing options and a document whose root element escapes stay silent.");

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
        context.RegisterCompilationStartAction(OnCompilationStart);
    }

    private static void OnCompilationStart(CompilationStartAnalysisContext context)
    {
        if (!SyntaxTokenScan.ContainsAny(context.Compilation, TriggerTokens, context.CancellationToken))
        {
            return;
        }

        context.RegisterSyntaxNodeAction(AnalyzeInvocation, SyntaxKind.InvocationExpression);
    }

    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        var name = InvocationNames.GetName(invocation);
        if (!string.Equals(name, DeserializeName, StringComparison.Ordinal)
            && !string.Equals(name, ParseName, StringComparison.Ordinal))
        {
            return;
        }

        if (TryMatchSerializer(invocation, context.SemanticModel, context.CancellationToken) is not null)
        {
            Report(context, SerializerDisplayName);
            return;
        }

        if (TryMatchDocument(invocation, context.SemanticModel, context.CancellationToken) is null)
        {
            return;
        }

        Report(context, DocumentDisplayName);
    }

    private static void Report(SyntaxNodeAnalysisContext context, string sourceName)
    {
        context.ReportDiagnostic(Diagnostic.Create(Rule, context.Node.GetLocation(), sourceName));
    }

    /// <summary>
    ///     Returns the input expression when the invocation is a
    ///     <c lang="csharp">JsonSerializer.Deserialize&lt;JsonElement&gt;</c> call with default options
    ///     and an input type that <c lang="csharp">JsonElement.Parse</c> accepts.
    /// </summary>
    internal static ExpressionSyntax? TryMatchSerializer(
        InvocationExpressionSyntax invocation,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (semanticModel.GetSymbolInfo(invocation, cancellationToken).Symbol is not IMethodSymbol method
            || !IsDeserializeMethod(method, semanticModel.Compilation))
        {
            return null;
        }

        return TryGetDefaultInput(invocation, method, out var input) ? input : null;
    }

    /// <summary>
    ///     Returns the match when the invocation parses a <c lang="csharp">JsonDocument</c> with default
    ///     options for a local whose next statement returns <c lang="csharp">RootElement.Clone()</c>.
    /// </summary>
    internal static DocumentMatch? TryMatchDocument(
        InvocationExpressionSyntax invocation,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (semanticModel.GetSymbolInfo(invocation, cancellationToken).Symbol is not IMethodSymbol method
            || !IsDocumentParseMethod(method, semanticModel.Compilation)
            || !TryGetDefaultInput(invocation, method, out var input)
            || input is null)
        {
            return null;
        }

        return TryGetClonedReturn(invocation, input);
    }

    /// <summary>
    ///     True when the options argument is absent, null, default, or an empty construction. Any
    ///     other expression can change parse behavior and must silence the rule.
    /// </summary>
    internal static bool IsDefaultOptionsArgument(ExpressionSyntax expression)
    {
        switch (expression)
        {
            case LiteralExpressionSyntax literal:
                return literal.IsKind(SyntaxKind.NullLiteralExpression)
                       || literal.IsKind(SyntaxKind.DefaultLiteralExpression);
            case DefaultExpressionSyntax:
                return true;
            case ObjectCreationExpressionSyntax creation:
                return HasNoArguments(creation.ArgumentList) && creation.Initializer is null;
            case ImplicitObjectCreationExpressionSyntax implicitCreation:
                return HasNoArguments(implicitCreation.ArgumentList) && implicitCreation.Initializer is null;
            default:
                return false;
        }
    }

    private static bool HasNoArguments(ArgumentListSyntax? argumentList)
    {
        return argumentList is null || argumentList.Arguments.Count is 0;
    }

    private static bool IsDeserializeMethod(IMethodSymbol method, Compilation compilation)
    {
        return string.Equals(method.Name, DeserializeName, StringComparison.Ordinal)
               && method.IsGenericMethod
               && method.TypeArguments.Length is 1
               && MetadataTypes.Contains(
                   MetadataTypes.Find(compilation, JsonSerializerMetadataName),
                   method.ContainingType)
               && MetadataTypes.Contains(
                   MetadataTypes.Find(compilation, JsonElementMetadataName),
                   method.TypeArguments[0])
               && HasSerializerParameters(method, compilation);
    }

    private static bool HasSerializerParameters(IMethodSymbol method, Compilation compilation)
    {
        if (method.Parameters.Length is < MinParameterCount or > MaxParameterCount)
        {
            return false;
        }

        var spanTypes = MetadataTypes.Find(compilation, ReadOnlySpanMetadataName);
        if (!IsStringOrCharOrByteOf(method.Parameters[0].Type, spanTypes))
        {
            return false;
        }

        if (method.Parameters.Length is MinParameterCount)
        {
            return true;
        }

        var optionsTypes = MetadataTypes.Find(compilation, JsonSerializerOptionsMetadataName);
        return MetadataTypes.Contains(optionsTypes, method.Parameters[1].Type);
    }

    private static bool IsDocumentParseMethod(IMethodSymbol method, Compilation compilation)
    {
        return string.Equals(method.Name, ParseName, StringComparison.Ordinal)
               && MetadataTypes.Contains(
                   MetadataTypes.Find(compilation, JsonDocumentMetadataName),
                   method.ContainingType)
               && HasDocumentParameters(method, compilation);
    }

    private static bool HasDocumentParameters(IMethodSymbol method, Compilation compilation)
    {
        if (method.Parameters.Length is < MinParameterCount or > MaxParameterCount)
        {
            return false;
        }

        var memoryTypes = MetadataTypes.Find(compilation, ReadOnlyMemoryMetadataName);
        if (!IsStringOrCharOrByteOf(method.Parameters[0].Type, memoryTypes))
        {
            return false;
        }

        if (method.Parameters.Length is MinParameterCount)
        {
            return true;
        }

        var optionsTypes = MetadataTypes.Find(compilation, JsonDocumentOptionsMetadataName);
        return MetadataTypes.Contains(optionsTypes, method.Parameters[1].Type);
    }

    private static bool IsStringOrCharOrByteOf(
        ITypeSymbol type,
        ImmutableArray<INamedTypeSymbol> genericTypes)
    {
        return type.SpecialType is SpecialType.System_String || IsCharOrByteOf(type, genericTypes);
    }

    private static bool IsCharOrByteOf(ITypeSymbol type, ImmutableArray<INamedTypeSymbol> genericTypes)
    {
        return MetadataTypes.ContainsOriginalDefinition(genericTypes, type)
               && type is INamedTypeSymbol { TypeArguments.Length: 1 } named
               && named.TypeArguments[0].SpecialType is SpecialType.System_Char or SpecialType.System_Byte;
    }

    private static bool TryGetDefaultInput(
        InvocationExpressionSyntax invocation,
        IMethodSymbol method,
        out ExpressionSyntax? input)
    {
        input = null;
        ExpressionSyntax? options = null;
        var positional = 0;

        foreach (var argument in invocation.ArgumentList.Arguments)
        {
            var parameterIndex = GetParameterIndex(argument, method, positional);
            if (argument.NameColon is null)
            {
                positional++;
            }

            if (!TryAssignArgument(argument, parameterIndex, method.Parameters.Length, ref input, ref options))
            {
                return false;
            }
        }

        return input is not null && (options is null || IsDefaultOptionsArgument(options));
    }

    private static int GetParameterIndex(ArgumentSyntax argument, IMethodSymbol method, int positional)
    {
        return argument.NameColon is null
            ? positional
            : FindParameterIndex(method, argument.NameColon.Name.Identifier.ValueText);
    }

    private static bool TryAssignArgument(
        ArgumentSyntax argument,
        int parameterIndex,
        int parameterCount,
        ref ExpressionSyntax? input,
        ref ExpressionSyntax? options)
    {
        if (parameterIndex is 0)
        {
            if (input is not null)
            {
                return false;
            }

            input = argument.Expression;
            return true;
        }

        if (parameterIndex is not 1 || parameterCount is not MaxParameterCount || options is not null)
        {
            return false;
        }

        options = argument.Expression;
        return true;
    }

    private static int FindParameterIndex(IMethodSymbol method, string name)
    {
        foreach (var parameter in method.Parameters)
        {
            if (string.Equals(parameter.Name, name, StringComparison.Ordinal))
            {
                return parameter.Ordinal;
            }
        }

        return -1;
    }

    private static DocumentMatch? TryGetClonedReturn(
        InvocationExpressionSyntax invocation,
        ExpressionSyntax input)
    {
        if (invocation.Parent is not EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax declarator }
            || declarator.Parent is not VariableDeclarationSyntax
            {
                Variables.Count: 1,
                Parent: LocalDeclarationStatementSyntax localDeclaration,
            }
            || localDeclaration.Parent is not BlockSyntax block)
        {
            return null;
        }

        var index = block.Statements.IndexOf(localDeclaration);
        if (index < 0
            || index + 1 >= block.Statements.Count
            || block.Statements[index + 1] is not ReturnStatementSyntax returnStatement
            || returnStatement.Expression is not { } returned
            || !IsClonedRootElement(returned, declarator.Identifier.ValueText))
        {
            return null;
        }

        return new DocumentMatch(input, block, returnStatement, index);
    }

    private static bool IsClonedRootElement(ExpressionSyntax expression, string documentName)
    {
        return expression is InvocationExpressionSyntax cloneInvocation
               && cloneInvocation.ArgumentList.Arguments.Count is 0
               && cloneInvocation.Expression is MemberAccessExpressionSyntax cloneAccess
               && string.Equals(cloneAccess.Name.Identifier.ValueText, CloneName, StringComparison.Ordinal)
               && cloneAccess.Expression is MemberAccessExpressionSyntax rootAccess
               && string.Equals(rootAccess.Name.Identifier.ValueText, RootElementName, StringComparison.Ordinal)
               && rootAccess.Expression is IdentifierNameSyntax identifier
               && string.Equals(identifier.Identifier.ValueText, documentName, StringComparison.Ordinal);
    }

    internal sealed class DocumentMatch(
        ExpressionSyntax input,
        BlockSyntax block,
        ReturnStatementSyntax returnStatement,
        int declarationIndex)
    {
        public ExpressionSyntax Input { get; } = input;

        public BlockSyntax Block { get; } = block;

        public ReturnStatementSyntax ReturnStatement { get; } = returnStatement;

        public int DeclarationIndex { get; } = declarationIndex;
    }
}
