using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Performance;

/// <summary>
///     E128373: A <c lang="csharp">Grpc.Core.Metadata.Entry</c> built from a key literal with an uppercase
///     ASCII letter lowercases the key on every call.
/// </summary>
/// <remarks>
///     The rule matches the <c lang="csharp">Metadata.Entry(string, string)</c> constructor and only a string
///     literal key. A non-literal key is silent, because its casing is unknown at compile time.
///     The rule runs only when the compilation has <c lang="csharp">Grpc.Core.Metadata.Entry</c>.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class GrpcMetadataKeyCasingAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128373";

    private const string EntryMetadataName = "Grpc.Core.Metadata+Entry";

    private const int ParameterCount = 2;

    private const string KeyParameterName = "key";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "gRPC metadata key is not lowercase",
        "gRPC metadata key '{0}' is not lowercase; the call allocates a lowercased copy on every call",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true,
        "Write the metadata key in lowercase so the call does not allocate a lowercased copy.");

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
            if (start.Compilation.GetTypeByMetadataName(EntryMetadataName) is not { } entry)
            {
                return;
            }

            start.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeCreation(nodeContext, entry),
                SyntaxKind.ObjectCreationExpression,
                SyntaxKind.ImplicitObjectCreationExpression);
        });
    }

    /// <summary>
    ///     Returns true when the literal is a string literal with an uppercase ASCII letter.
    ///     The analyzer and the fix provider call this one helper.
    /// </summary>
    internal static bool IsUppercaseKeyLiteral(ExpressionSyntax expression)
    {
        return expression is LiteralExpressionSyntax literal
               && literal.IsKind(SyntaxKind.StringLiteralExpression)
               && HasUppercaseAscii(literal.Token.ValueText);
    }

    /// <summary>
    ///     Lowercases the ASCII letters of <paramref name="value" /> and leaves every other character unchanged.
    /// </summary>
    internal static string ToAsciiLowercase(string value)
    {
        var characters = value.ToCharArray();
        for (var index = 0; index < characters.Length; index++)
        {
            if (characters[index] is >= 'A' and <= 'Z')
            {
                characters[index] = (char)(characters[index] + ('a' - 'A'));
            }
        }

        return new string(characters);
    }

    private static bool HasUppercaseAscii(string value)
    {
        foreach (var character in value)
        {
            if (character is >= 'A' and <= 'Z')
            {
                return true;
            }
        }

        return false;
    }

    private static void AnalyzeCreation(SyntaxNodeAnalysisContext context, INamedTypeSymbol entry)
    {
        var creation = (BaseObjectCreationExpressionSyntax)context.Node;
        if (creation.ArgumentList is not { Arguments.Count: ParameterCount } list
            || context.SemanticModel.GetSymbolInfo(creation, context.CancellationToken).Symbol is not IMethodSymbol constructor
            || !TypeSymbols.Matches(constructor.ContainingType, entry)
            || constructor.Parameters.Length is not ParameterCount
            || constructor.Parameters[0].Type.SpecialType is not SpecialType.System_String
            || constructor.Parameters[1].Type.SpecialType is not SpecialType.System_String
            || FindKeyArgument(list.Arguments, constructor) is not { } keyArgument
            || !IsUppercaseKeyLiteral(keyArgument.Expression))
        {
            return;
        }

        var key = keyArgument.Expression;
        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            key.GetLocation(),
            ((LiteralExpressionSyntax)key).Token.ValueText));
    }

    private static ArgumentSyntax? FindKeyArgument(
        SeparatedSyntaxList<ArgumentSyntax> arguments,
        IMethodSymbol constructor)
    {
        for (var index = 0; index < arguments.Count; index++)
        {
            var argument = arguments[index];
            var parameterName = argument.NameColon is { } colon
                ? colon.Name.Identifier.ValueText
                : constructor.Parameters[index].Name;

            if (string.Equals(parameterName, KeyParameterName, StringComparison.Ordinal))
            {
                return argument;
            }
        }

        return null;
    }
}
