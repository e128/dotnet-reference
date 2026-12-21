using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128422: A shared state or cache file is written in place through <c lang="csharp">File.Create</c> or
///     a <c lang="csharp">File.WriteAll*</c> method in a method that serializes state. A cancellation or a
///     concurrent writer can truncate the file and lose every entry.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CacheFileWrittenInPlaceAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128422";

    private const string FileMetadataName = "System.IO.File";

    private static readonly ImmutableHashSet<string> WriteMethodNames = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "Create",
        "WriteAllText",
        "WriteAllTextAsync",
        "WriteAllBytes",
        "WriteAllBytesAsync",
        "WriteAllLines",
        "WriteAllLinesAsync");

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Shared state file is written in place",
        "File '{0}' is written in place with no atomic commit{1}",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "A shared state or cache file that is overwritten in place loses its entries when a write is canceled or two writers overlap. Write to a temp file in the same directory, then commit it atomically.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    internal static bool IsWriteMethodName(string name)
    {
        return WriteMethodNames.Contains(name);
    }

    internal static bool IsSerializationCall(IMethodSymbol method)
    {
        return method.Name.IndexOf("Serialize", StringComparison.OrdinalIgnoreCase) >= 0
               || (string.Equals(method.Name, "WriteObject", StringComparison.Ordinal)
                   && method.ContainingType?.Name.EndsWith("Serializer", StringComparison.Ordinal) is true);
    }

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
            if (start.Compilation.GetTypeByMetadataName(FileMetadataName) is not { } fileType)
            {
                return;
            }

            start.RegisterOperationAction(
                operation => Analyze(operation, fileType),
                OperationKind.Invocation);
        });
    }

    private static void Analyze(OperationAnalysisContext context, INamedTypeSymbol fileType)
    {
        var invocation = (IInvocationOperation)context.Operation;
        if (!IsStateWrite(invocation, fileType) || context.Operation.SemanticModel is not { } model)
        {
            return;
        }

        var candidate = FindCandidate(context, invocation, model, fileType);
        if (candidate is null)
        {
            return;
        }

        var note = candidate.IsLocalApplicationData ? " The path is under LocalApplicationData" : string.Empty;
        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            invocation.Syntax.GetLocation(),
            candidate.PathText,
            note));
    }

    private static bool IsStateWrite(IInvocationOperation invocation, INamedTypeSymbol fileType)
    {
        return SymbolEqualityComparer.Default.Equals(invocation.TargetMethod.ContainingType, fileType)
               && IsWriteMethodName(invocation.TargetMethod.Name);
    }

    private static CacheFilePathState? FindCandidate(
        OperationAnalysisContext context,
        IInvocationOperation invocation,
        SemanticModel model,
        INamedTypeSymbol fileType)
    {
        if (CacheFilePathAnalysis.GetPathExpression(invocation) is not { } path
            || FindContainingMember(invocation.Syntax) is not { } member
            || !ContainsSerializationCall(member, model, context.CancellationToken))
        {
            return null;
        }

        var enclosingType = FindEnclosingType(invocation.Syntax, model, context.CancellationToken);
        if (enclosingType is null)
        {
            return null;
        }

        var state = CacheFilePathAnalysis.Analyze(path, model, enclosingType, context.CancellationToken);
        if (state.IsTempOrRandom || state.RootSymbols.Count is 0)
        {
            return null;
        }

        if (!CacheFilePathAnalysis.TypeReadsPathBack(
                state.RootSymbols,
                fileType,
                enclosingType,
                model,
                context.CancellationToken))
        {
            return null;
        }

        state.PathText = path.ToString();
        return state;
    }

    private static SyntaxNode? FindContainingMember(SyntaxNode node)
    {
        foreach (var ancestor in node.Ancestors())
        {
            if (ancestor is BaseMethodDeclarationSyntax or AccessorDeclarationSyntax or LocalFunctionStatementSyntax)
            {
                return ancestor;
            }

            if (ancestor is TypeDeclarationSyntax)
            {
                return null;
            }
        }

        return null;
    }

    private static INamedTypeSymbol? FindEnclosingType(
        SyntaxNode node,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        foreach (var ancestor in node.AncestorsAndSelf())
        {
            if (ancestor is TypeDeclarationSyntax declaration)
            {
                return model.GetDeclaredSymbol(declaration, cancellationToken) as INamedTypeSymbol;
            }
        }

        return null;
    }

    private static bool ContainsSerializationCall(
        SyntaxNode member,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        foreach (var invocation in member.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            if (model.GetSymbolInfo(invocation, cancellationToken).Symbol is IMethodSymbol method
                && IsSerializationCall(method))
            {
                return true;
            }
        }

        return false;
    }
}
