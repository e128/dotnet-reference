using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Style;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(WallClockElapsedCodeFixProvider))]
[Shared]
public sealed class WallClockElapsedCodeFixProvider : E128CodeFixProviderBase
{
    private const string StopwatchName = "Stopwatch";
    private const string GetTimestampName = "GetTimestamp";
    private const string GetElapsedTimeName = "GetElapsedTime";
    private const string QualifiedStopwatch = "global::System.Diagnostics.Stopwatch";

    public override ImmutableArray<string> FixableDiagnosticIds => [WallClockElapsedAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var model = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (model is null)
        {
            return;
        }

        var diagnostic = context.Diagnostics[0];
        if (!TryBuildPlan(root, model, diagnostic, context.CancellationToken, out var plan) || plan is null)
        {
            return;
        }

        var document = context.Document;
        var resolvedPlan = plan;
        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Measure elapsed time with Stopwatch",
            "UseStopwatchElapsedTime",
            _ => Task.FromResult(document.WithSyntaxRoot(Rewrite(root, model, resolvedPlan))));
    }

    private static bool TryBuildPlan(
        SyntaxNode root,
        SemanticModel model,
        Diagnostic diagnostic,
        CancellationToken cancellationToken,
        out Plan? plan)
    {
        plan = null;
        if (diagnostic.AdditionalLocations.Count is 0
            || !TryResolveStopwatch(model.Compilation, out var stopwatch)
            || !TryResolveDeclaration(root, diagnostic, model, out var target, cancellationToken)
            || !TryCollectSubtractions(diagnostic, root, model, target, out var subtractions, cancellationToken))
        {
            return false;
        }

        plan = new Plan(target.Declaration, target.Declarator, subtractions, stopwatch);
        return true;
    }

    private static bool TryResolveStopwatch(
        Compilation compilation,
        [NotNullWhen(true)] out INamedTypeSymbol? stopwatch)
    {
        var timeSpan = compilation.GetTypeByMetadataName(WallClockElapsedAnalyzer.TimeSpanTypeName);
        stopwatch = compilation.GetTypeByMetadataName(WallClockElapsedAnalyzer.StopwatchTypeName);
        return timeSpan is not null
            && stopwatch is not null
            && HasStaticMethod(
                stopwatch,
                GetTimestampName,
                static method => method.Parameters.Length is 0 && method.ReturnType.SpecialType is SpecialType.System_Int64)
            && HasStaticMethod(
                stopwatch,
                GetElapsedTimeName,
                method => method.Parameters.Length is 1
                          && method.Parameters[0].Type.SpecialType is SpecialType.System_Int64
                          && SymbolEqualityComparer.Default.Equals(method.ReturnType, timeSpan));
    }

    private static bool TryResolveDeclaration(
        SyntaxNode root,
        Diagnostic diagnostic,
        SemanticModel model,
        [NotNullWhen(true)] out DeclarationTarget? target,
        CancellationToken cancellationToken)
    {
        target = null;
        if (root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true)
                .FirstAncestorOrSelf<VariableDeclaratorSyntax>() is not { Initializer: { } initializer } declarator
            || initializer.Value.Span != diagnostic.Location.SourceSpan
            || model.GetSymbolInfo(initializer.Value, cancellationToken).Symbol is not IPropertySymbol { IsStatic: true } clock
            || !IsSimpleDeclaration(declarator, out var declaration)
            || model.GetDeclaredSymbol(declarator, cancellationToken) is not ILocalSymbol local)
        {
            return false;
        }

        target = new DeclarationTarget(declaration, declarator, clock, local);
        return true;
    }

    private static bool IsSimpleDeclaration(
        VariableDeclaratorSyntax declarator,
        [NotNullWhen(true)] out VariableDeclarationSyntax? declaration)
    {
        declaration = null;
        if (declarator.Parent is not VariableDeclarationSyntax { Variables.Count: 1 } found
            || found.Parent is not LocalDeclarationStatementSyntax statement
            || statement.Modifiers.Count is not 0
            || statement.UsingKeyword.RawKind is not 0)
        {
            return false;
        }

        declaration = found;
        return true;
    }

    private static bool TryCollectSubtractions(
        Diagnostic diagnostic,
        SyntaxNode root,
        SemanticModel model,
        DeclarationTarget target,
        out List<BinaryExpressionSyntax> subtractions,
        CancellationToken cancellationToken)
    {
        subtractions = [];
        foreach (var location in diagnostic.AdditionalLocations)
        {
            if (!ReferenceEquals(location.SourceTree, root.SyntaxTree)
                || root.FindNode(location.SourceSpan, getInnermostNodeForTie: true) is not BinaryExpressionSyntax binary
                || !binary.IsKind(SyntaxKind.SubtractExpression)
                || binary.Span != location.SourceSpan
                || !SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(binary.Left, cancellationToken).Symbol, target.Clock)
                || binary.Right is not IdentifierNameSyntax right
                || !SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(right, cancellationToken).Symbol, target.Local))
            {
                return false;
            }

            subtractions.Add(binary);
        }

        return true;
    }

    private sealed class DeclarationTarget(
        VariableDeclarationSyntax declaration,
        VariableDeclaratorSyntax declarator,
        IPropertySymbol clock,
        ILocalSymbol local)
    {
        internal VariableDeclarationSyntax Declaration { get; } = declaration;

        internal VariableDeclaratorSyntax Declarator { get; } = declarator;

        internal IPropertySymbol Clock { get; } = clock;

        internal ILocalSymbol Local { get; } = local;
    }

    private static bool HasStaticMethod(INamedTypeSymbol type, string name, Func<IMethodSymbol, bool> matches)
    {
        return type.GetMembers(name)
            .OfType<IMethodSymbol>()
            .Any(method => method is { IsStatic: true, TypeArguments.Length: 0 } && matches(method));
    }

    private static SyntaxNode Rewrite(SyntaxNode root, SemanticModel model, Plan plan)
    {
        var targets = new List<SyntaxNode>(plan.Subtractions.Count + 1) { plan.Declaration };
        targets.AddRange(plan.Subtractions);

        return root.ReplaceNodes(
            targets,
            (original, _) => original is BinaryExpressionSyntax subtraction
                ? Call(model, subtraction.SpanStart, plan.Stopwatch, GetElapsedTimeName, subtraction.Right).WithTriviaFrom(subtraction)
                : RewriteDeclaration(model, plan));
    }

    private static VariableDeclarationSyntax RewriteDeclaration(SemanticModel model, Plan plan)
    {
        var declaration = plan.Declaration;
        var declarator = plan.Declarator;
        if (declarator.Initializer is not { } initializer)
        {
            return declaration;
        }

        var timestamp = Call(model, declarator.SpanStart, plan.Stopwatch, GetTimestampName, null)
            .WithTriviaFrom(initializer.Value);
        var type = declaration.Type.IsVar
            ? declaration.Type
            : SyntaxFactory.PredefinedType(SyntaxFactory.Token(SyntaxKind.LongKeyword)).WithTriviaFrom(declaration.Type);

        return declaration
            .WithType(type)
            .WithVariables(SyntaxFactory.SingletonSeparatedList(declarator.WithInitializer(initializer.WithValue(timestamp))));
    }

    private static InvocationExpressionSyntax Call(
        SemanticModel model,
        int position,
        INamedTypeSymbol stopwatch,
        string method,
        ExpressionSyntax? argument)
    {
        var receiver = IsSimpleNameBound(model, position, stopwatch)
            ? SyntaxFactory.IdentifierName(StopwatchName)
            : SyntaxFactory.ParseExpression(QualifiedStopwatch);
        var access = SyntaxFactory.MemberAccessExpression(
            SyntaxKind.SimpleMemberAccessExpression,
            receiver,
            SyntaxFactory.IdentifierName(method));
        var arguments = argument is null
            ? SyntaxFactory.ArgumentList()
            : SyntaxFactory.ArgumentList(SyntaxFactory.SingletonSeparatedList(
                SyntaxFactory.Argument(argument.WithoutTrivia())));
        return SyntaxFactory.InvocationExpression(access, arguments);
    }

    private static bool IsSimpleNameBound(SemanticModel model, int position, INamedTypeSymbol stopwatch)
    {
        var symbols = model.LookupSymbols(position, name: StopwatchName);
        return symbols.Length is 1 && SymbolEqualityComparer.Default.Equals(symbols[0], stopwatch);
    }

    private sealed class Plan(
        VariableDeclarationSyntax declaration,
        VariableDeclaratorSyntax declarator,
        List<BinaryExpressionSyntax> subtractions,
        INamedTypeSymbol stopwatch)
    {
        internal VariableDeclarationSyntax Declaration { get; } = declaration;

        internal VariableDeclaratorSyntax Declarator { get; } = declarator;

        internal List<BinaryExpressionSyntax> Subtractions { get; } = subtractions;

        internal INamedTypeSymbol Stopwatch { get; } = stopwatch;
    }
}
