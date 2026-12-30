using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Security;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class GroupAntiforgeryOverrideAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128482";

    private const string DisableAntiforgeryName = "DisableAntiforgery";
    private const string WithMetadataName = "WithMetadata";
    private const string MapGroupName = "MapGroup";

    private static readonly ImmutableHashSet<string> EndpointMapNames = ImmutableHashSet.Create(
        StringComparer.Ordinal, "Map", "MapGet", "MapPost", "MapPut", "MapPatch", "MapDelete", "MapMethods", "MapFallback");

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Route group overrides endpoint antiforgery requirement",
        "Route group '{0}' disables antiforgery required by this endpoint",
        "E128-Security",
        DiagnosticSeverity.Warning,
        true,
        "A group-wide DisableAntiforgery convention runs after endpoint metadata is added. Configure the group and the endpoint to agree on antiforgery validation.");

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
            if (start.Compilation.GetTypeByMetadataName("Microsoft.AspNetCore.Routing.RouteGroupBuilder") is not { } routeGroup
                || start.Compilation.GetTypeByMetadataName("Microsoft.AspNetCore.Builder.EndpointRouteBuilderExtensions") is not { } routeExtensions
                || start.Compilation.GetTypeByMetadataName("Microsoft.AspNetCore.Builder.RoutingEndpointConventionBuilderExtensions") is not { } conventions
                || start.Compilation.GetTypeByMetadataName("Microsoft.AspNetCore.Antiforgery.RequireAntiforgeryTokenAttribute") is not { } requiredAttribute
                || conventions.GetMembers(DisableAntiforgeryName).IsEmpty
                || !SyntaxTokenScan.ContainsAny(start.Compilation, [DisableAntiforgeryName], start.CancellationToken))
            {
                return;
            }

            var types = new RoutingTypes(routeGroup, routeExtensions, conventions, requiredAttribute);
            start.RegisterOperationBlockAction(blockContext => AnalyzeBlocks(blockContext, types));
        });
    }

    private static void AnalyzeBlocks(OperationBlockAnalysisContext context, RoutingTypes types)
    {
        foreach (var operation in context.OperationBlocks)
        {
            var block = operation as IBlockOperation ?? (operation as IMethodBodyOperation)?.BlockBody;
            if (block is not null)
            {
                AnalyzeBlock(context, block, types);
            }
        }
    }

    private static void AnalyzeBlock(OperationBlockAnalysisContext context, IBlockOperation block, RoutingTypes types)
    {
        var groups = new Dictionary<ILocalSymbol, bool>(SymbolEqualityComparer.Default);
        var directReferences = new HashSet<ILocalReferenceOperation>();
        var requiredEndpoints = new List<(ILocalSymbol Group, SyntaxNode Syntax)>();

        foreach (var statement in block.Operations)
        {
            if (statement is IReturnOperation or IBranchOperation or IExpressionStatementOperation { Operation: IThrowOperation })
            {
                break;
            }

            if (statement is IVariableDeclarationGroupOperation declarationGroup)
            {
                RegisterGroups(declarationGroup, groups, types);
            }
            else if (statement is IExpressionStatementOperation { Operation: IInvocationOperation invocation } && groups.Count > 0)
            {
                RegisterInvocation(invocation, groups, directReferences, requiredEndpoints, types);
            }
        }

        if (requiredEndpoints.Count is 0)
        {
            return;
        }

        ReportDirectConflicts(context, block, groups, directReferences, requiredEndpoints);
    }

    private static void ReportDirectConflicts(
        OperationBlockAnalysisContext context,
        IBlockOperation block,
        Dictionary<ILocalSymbol, bool> groups,
        HashSet<ILocalReferenceOperation> directReferences,
        List<(ILocalSymbol Group, SyntaxNode Syntax)> requiredEndpoints)
    {
        foreach (var operation in block.Descendants())
        {
            if (operation is ILocalReferenceOperation reference && !directReferences.Contains(reference))
            {
                _ = groups.Remove(reference.Local);
            }
        }

        foreach (var (group, syntax) in requiredEndpoints)
        {
            if (groups.TryGetValue(group, out var disabled) && disabled)
            {
                context.ReportDiagnostic(Diagnostic.Create(Rule, syntax.GetLocation(), group.Name));
            }
        }
    }

    private static void RegisterGroups(
        IVariableDeclarationGroupOperation declarationGroup,
        Dictionary<ILocalSymbol, bool> groups,
        RoutingTypes types)
    {
        foreach (var declaration in declarationGroup.Declarations)
        {
            foreach (var declarator in declaration.Declarators)
            {
                if (declarator.Initializer?.Value is not IInvocationOperation invocation
                    || !SymbolEqualityComparer.Default.Equals(declarator.Symbol.Type, types.RouteGroup))
                {
                    continue;
                }

                var disabled = IsExtension(invocation, types.Conventions, DisableAntiforgeryName);
                var initializer = disabled ? Receiver(invocation) : invocation;
                if (initializer is IInvocationOperation mapGroup && IsExtension(mapGroup, types.RouteExtensions, MapGroupName))
                {
                    groups.Add(declarator.Symbol, disabled);
                }
            }
        }
    }

    private static void RegisterInvocation(
        IInvocationOperation invocation,
        Dictionary<ILocalSymbol, bool> groups,
        HashSet<ILocalReferenceOperation> directReferences,
        List<(ILocalSymbol Group, SyntaxNode Syntax)> requiredEndpoints,
        RoutingTypes types)
    {
        var attachesMetadata = IsExtension(invocation, types.Conventions, WithMetadataName);
        var mapping = attachesMetadata ? Receiver(invocation) as IInvocationOperation : invocation;
        if (mapping is null || Receiver(mapping) is not ILocalReferenceOperation reference || !groups.ContainsKey(reference.Local))
        {
            return;
        }

        if (!attachesMetadata && IsExtension(mapping, types.Conventions, DisableAntiforgeryName))
        {
            directReferences.Add(reference);
            groups[reference.Local] = true;
            return;
        }

        if (!IsEndpointMap(mapping, types.RouteExtensions))
        {
            return;
        }

        directReferences.Add(reference);
        var requiresAntiforgery = attachesMetadata
            ? RequiresMetadata(invocation, types.RequiredAttribute)
            : RequiresHandler(mapping, types.RequiredAttribute);
        if (!requiresAntiforgery)
        {
            return;
        }

        requiredEndpoints.Add((reference.Local, mapping.Syntax));
    }

    private static bool RequiresMetadata(IInvocationOperation invocation, INamedTypeSymbol requiredAttribute)
    {
        return LastArgument(invocation) is IArrayCreationOperation { Initializer: { ElementValues.Length: 1 } initializer }
               && OperationUnwrapper.ImplicitNonUserDefinedConversions(initializer.ElementValues[0]) is IObjectCreationOperation { Arguments.Length: 1 } creation
               && SymbolEqualityComparer.Default.Equals(creation.Type, requiredAttribute)
               && creation.Arguments[0].Value.ConstantValue is { HasValue: true, Value: true };
    }

    private static bool RequiresHandler(IInvocationOperation invocation, INamedTypeSymbol requiredAttribute)
    {
        var handler = OperationUnwrapper.ImplicitNonUserDefinedConversions(LastArgument(invocation));
        if (handler is not IDelegateCreationOperation creation)
        {
            return false;
        }

        var method = creation.Target switch
        {
            IAnonymousFunctionOperation lambda => lambda.Symbol,
            IMethodReferenceOperation reference => reference.Method,
            _ => null,
        };
        if (method is null)
        {
            return false;
        }

        foreach (var attribute in method.GetAttributes())
        {
            if (SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, requiredAttribute)
                && attribute.ConstructorArguments.Length is 1
                && attribute.ConstructorArguments[0].Value is true)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsEndpointMap(IInvocationOperation invocation, INamedTypeSymbol routeExtensions)
    {
        return EndpointMapNames.Contains(invocation.TargetMethod.Name)
               && invocation.TargetMethod.IsExtensionMethod
               && SymbolEqualityComparer.Default.Equals(invocation.TargetMethod.ContainingType, routeExtensions);
    }

    private static bool IsExtension(IInvocationOperation invocation, INamedTypeSymbol type, string name)
    {
        var method = invocation.TargetMethod;
        return string.Equals(method.Name, name, StringComparison.Ordinal)
               && method.IsExtensionMethod
               && SymbolEqualityComparer.Default.Equals(method.ContainingType, type);
    }

    private static IOperation? Receiver(IInvocationOperation invocation)
    {
        return OperationUnwrapper.ImplicitNonUserDefinedConversions(invocation.Instance ?? Argument(invocation, 0));
    }

    private static IOperation? LastArgument(IInvocationOperation invocation)
    {
        return Argument(invocation, invocation.TargetMethod.Parameters.Length - 1);
    }

    private static IOperation? Argument(IInvocationOperation invocation, int ordinal)
    {
        foreach (var argument in invocation.Arguments)
        {
            if (argument.Parameter?.Ordinal == ordinal)
            {
                return argument.Value;
            }
        }

        return null;
    }

    private sealed class RoutingTypes
    {
        internal RoutingTypes(
            INamedTypeSymbol routeGroup,
            INamedTypeSymbol routeExtensions,
            INamedTypeSymbol conventions,
            INamedTypeSymbol requiredAttribute)
        {
            RouteGroup = routeGroup;
            RouteExtensions = routeExtensions;
            Conventions = conventions;
            RequiredAttribute = requiredAttribute;
        }

        internal INamedTypeSymbol RouteGroup { get; }

        internal INamedTypeSymbol RouteExtensions { get; }

        internal INamedTypeSymbol Conventions { get; }

        internal INamedTypeSymbol RequiredAttribute { get; }
    }
}
