using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Reliability;

public sealed partial class PreferUsingAnalyzer
{
    private sealed class Usage(
        ExpressionStatementSyntax dispose,
        ILocalSymbol local,
        ExpressionSyntax initializer,
        LocalDeclarationStatementSyntax declaration,
        BlockSyntax disposeBlock,
        BlockSyntax declarationBlock,
        bool sameBlock)
    {
        internal ExpressionStatementSyntax Dispose { get; } = dispose;

        internal ILocalSymbol Local { get; } = local;

        internal ExpressionSyntax InitialValue { get; } = initializer;

        internal LocalDeclarationStatementSyntax DeclaredStatement { get; } = declaration;

        internal BlockSyntax DisposeBlock { get; } = disposeBlock;

        internal BlockSyntax DeclarationBlock { get; } = declarationBlock;

        internal bool SameBlock { get; } = sameBlock;
    }
}
