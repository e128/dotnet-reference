using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128419: Reports a <c lang="csharp">JsonSerializer</c> call on a closed type without
///     <c lang="csharp">InferClosedTypePolymorphism</c>. Derived members then drop from the payload
///     with no error.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class InferClosedTypePolymorphismAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128419";

    internal const string JsonSerializerMetadataName = "System.Text.Json.JsonSerializer";

    internal const string JsonSerializerOptionsMetadataName = "System.Text.Json.JsonSerializerOptions";

    internal const string PropertyName = "InferClosedTypePolymorphism";

    private const string ClosedModifier = "closed";

    private static readonly ImmutableHashSet<string> SerializerMethodNames = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "Serialize",
        "Deserialize",
        "SerializeAsync",
        "DeserializeAsync");

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Closed type serialized without InferClosedTypePolymorphism",
        "This call serializes a closed type without InferClosedTypePolymorphism. Derived members are dropped.",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "A closed hierarchy serializes through its base type by default. Members that only the " +
        "derived type declares leave the payload unless InferClosedTypePolymorphism infers them.");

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
            var serializerTypes = MetadataTypes.Find(start.Compilation, JsonSerializerMetadataName);
            if (serializerTypes.IsEmpty)
            {
                return;
            }

            start.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeInvocation(nodeContext, serializerTypes),
                SyntaxKind.InvocationExpression);
        });
    }

    private static void AnalyzeInvocation(
        SyntaxNodeAnalysisContext context,
        ImmutableArray<INamedTypeSymbol> serializerTypes)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (TryMatch(invocation, context.SemanticModel, serializerTypes, context.CancellationToken) is null)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.GetLocation()));
    }

    internal static ClosedMatch? TryMatch(
        InvocationExpressionSyntax invocation,
        SemanticModel semanticModel,
        ImmutableArray<INamedTypeSymbol> serializerTypes,
        System.Threading.CancellationToken cancellationToken)
    {
        if (semanticModel.GetSymbolInfo(invocation, cancellationToken).Symbol is not IMethodSymbol method
            || !IsSerializerCall(method, serializerTypes)
            || !IsClosedType(method.TypeArguments[0], cancellationToken)
            || !TryGetOptionsArgument(invocation, method, out var optionsArgument))
        {
            return null;
        }

        return ClassifyOptions(optionsArgument, invocation);
    }

    internal static bool HasRemedy(Compilation compilation)
    {
        foreach (var type in MetadataTypes.Find(compilation, JsonSerializerOptionsMetadataName))
        {
            foreach (var member in type.GetMembers(PropertyName))
            {
                if (member is IPropertySymbol)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool IsSerializerCall(IMethodSymbol method, ImmutableArray<INamedTypeSymbol> serializerTypes)
    {
        return method.IsGenericMethod
               && method.TypeArguments.Length is 1
               && MetadataTypes.Contains(serializerTypes, method.ContainingType)
               && SerializerMethodNames.Contains(method.Name);
    }

    private static bool IsClosedType(ITypeSymbol type, System.Threading.CancellationToken cancellationToken)
    {
        var symbol = type.OriginalDefinition;
        foreach (var reference in symbol.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax(cancellationToken) is BaseTypeDeclarationSyntax declaration
                && HasClosedModifier(declaration))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasClosedModifier(BaseTypeDeclarationSyntax declaration)
    {
        foreach (var modifier in declaration.Modifiers)
        {
            if (string.Equals(modifier.ValueText, ClosedModifier, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryGetOptionsArgument(
        InvocationExpressionSyntax invocation,
        IMethodSymbol method,
        out ArgumentSyntax? optionsArgument)
    {
        optionsArgument = null;
        var positional = 0;
        foreach (var argument in invocation.ArgumentList.Arguments)
        {
            var parameter = GetParameter(argument, method, positional);
            if (argument.NameColon is null)
            {
                positional++;
            }

            if (parameter is not null && string.Equals(parameter.Name, "options", StringComparison.Ordinal))
            {
                optionsArgument = argument;
                return true;
            }
        }

        return method.Parameters.Any(static parameter =>
            string.Equals(parameter.Name, "options", StringComparison.Ordinal));
    }

    private static IParameterSymbol? GetParameter(ArgumentSyntax argument, IMethodSymbol method, int positional)
    {
        if (argument.NameColon is not null)
        {
            foreach (var parameter in method.Parameters)
            {
                if (string.Equals(parameter.Name, argument.NameColon.Name.Identifier.ValueText, StringComparison.Ordinal))
                {
                    return parameter;
                }
            }

            return null;
        }

        return positional < method.Parameters.Length ? method.Parameters[positional] : null;
    }

    private static ClosedMatch? ClassifyOptions(ArgumentSyntax? optionsArgument, InvocationExpressionSyntax invocation)
    {
        if (optionsArgument is null)
        {
            return new ClosedMatch(OptionsFixKind.InsertOptions, invocation, null, null, null);
        }

        return optionsArgument.Expression switch
        {
            ObjectCreationExpressionSyntax creation => ClassifyCreation(creation, invocation, null),
            ImplicitObjectCreationExpressionSyntax creation => ClassifyCreation(null, invocation, creation),
            _ => new ClosedMatch(OptionsFixKind.ReportOnly, invocation, optionsArgument, null, null)
        };
    }

    private static ClosedMatch? ClassifyCreation(
        ObjectCreationExpressionSyntax? creation,
        InvocationExpressionSyntax invocation,
        ImplicitObjectCreationExpressionSyntax? implicitCreation)
    {
        var initializer = creation?.Initializer ?? implicitCreation?.Initializer;
        var assignment = initializer?.Expressions
            .OfType<AssignmentExpressionSyntax>()
            .FirstOrDefault(static assign => string.Equals(
                (assign.Left as IdentifierNameSyntax)?.Identifier.ValueText,
                PropertyName,
                StringComparison.Ordinal));
        if (assignment is not null)
        {
            return assignment.Right.IsKind(SyntaxKind.TrueLiteralExpression)
                ? null
                : new ClosedMatch(OptionsFixKind.FlipToTrue, invocation, null, assignment, null);
        }

        var creationNode = (BaseObjectCreationExpressionSyntax?)creation ?? implicitCreation;
        return new ClosedMatch(OptionsFixKind.AddAssignment, invocation, null, null, creationNode);
    }

    internal enum OptionsFixKind
    {
        InsertOptions = 0,

        AddAssignment = 1,

        FlipToTrue = 2,

        ReportOnly = 3
    }

    internal sealed class ClosedMatch(
        OptionsFixKind fixKind,
        InvocationExpressionSyntax invocation,
        ArgumentSyntax? optionsArgument,
        AssignmentExpressionSyntax? existingAssignment,
        BaseObjectCreationExpressionSyntax? optionsCreation)
    {
        public OptionsFixKind FixKind { get; } = fixKind;

        public InvocationExpressionSyntax Invocation { get; } = invocation;

        public ArgumentSyntax? OptionsArgument { get; } = optionsArgument;

        public AssignmentExpressionSyntax? ExistingAssignment { get; } = existingAssignment;

        public BaseObjectCreationExpressionSyntax? OptionsCreation { get; } = optionsCreation;
    }
}
