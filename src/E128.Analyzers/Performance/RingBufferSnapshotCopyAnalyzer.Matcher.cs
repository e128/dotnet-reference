using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Performance;

public sealed partial class RingBufferSnapshotCopyAnalyzer
{
    private sealed partial class Matcher
    {
        private readonly ForStatementSyntax _loop;
        private readonly SemanticModel _model;
        private readonly Types _types;
        private CancellationToken CancellationToken { get; }
        private BlockSyntax? _block;
        private ILocalSymbol? _loopVariable;
        private ILocalSymbol? _boundSymbol;
        private ILocalSymbol? _sizeSymbol;
        private ILocalSymbol? _indexSymbol;
        private ILocalSymbol? _targetSymbol;
        private ISymbol? _sourceSymbol;
        private IdentifierNameSyntax? _boundName;
        private IdentifierNameSyntax? _sourceName;
        private IdentifierNameSyntax? _targetName;
        private VariableDeclaratorSyntax? _sizeDeclarator;
        private IdentifierNameSyntax? _indexName;
        private ExpressionSyntax? _cancellationReceiver;

        internal Matcher(
            ForStatementSyntax loop,
            SemanticModel model,
            Types types,
            CancellationToken cancellationToken)
        {
            _loop = loop;
            _model = model;
            _types = types;
            CancellationToken = cancellationToken;
        }

        internal RingBufferSnapshotCopyMatch? Match()
        {
            if (!TryReadHeader()
                || !TryReadDeclarations()
                || !TryReadBody()
                || !TryReadInitialBase()
                || _sourceName is null
                || _targetName is null
                || _sizeDeclarator is null
                || _boundName is null
                || _indexName is null)
            {
                return null;
            }

            return new RingBufferSnapshotCopyMatch(
                _loop,
                Text(_sourceName),
                Text(_targetName),
                _sizeDeclarator.Identifier.Text,
                Text(_boundName),
                Text(_indexName),
                new RingBufferSnapshotCopyBindings(_cancellationReceiver, _indexSymbol, _targetSymbol));
        }

        private bool TryReadHeader()
        {
            if (!TryGetLoopParts(out var block, out var declaration, out var boundName))
            {
                return false;
            }

            if (!HasMatchingCondition(declaration)
                || _model.GetDeclaredSymbol(declaration.Variables[0], CancellationToken) is not ILocalSymbol loopVariable
                || _model.GetSymbolInfo(boundName, CancellationToken).Symbol is not ILocalSymbol boundSymbol)
            {
                return false;
            }

            _block = block;
            _loopVariable = loopVariable;
            _boundSymbol = boundSymbol;
            _boundName = boundName;
            return true;
        }

        private bool TryGetLoopParts(
            [NotNullWhen(true)] out BlockSyntax? block,
            [NotNullWhen(true)] out VariableDeclarationSyntax? declaration,
            [NotNullWhen(true)] out IdentifierNameSyntax? boundName)
        {
            block = null;
            declaration = null;
            boundName = null;
            if (_loop.Parent is not BlockSyntax parent
                || _loop.Declaration is not { Variables.Count: 1 } variables
                || _loop.Condition is not BinaryExpressionSyntax condition
                || !condition.IsKind(SyntaxKind.LessThanExpression)
                || condition.Right is not IdentifierNameSyntax right)
            {
                return false;
            }

            block = parent;
            declaration = variables;
            boundName = right;
            return true;
        }

        private bool HasMatchingCondition(VariableDeclarationSyntax declaration)
        {
            if (_loop.Condition is not BinaryExpressionSyntax { Left: IdentifierNameSyntax left })
            {
                return false;
            }

            var declarator = declaration.Variables[0];
            return string.Equals(
                       left.Identifier.ValueText,
                       declarator.Identifier.ValueText,
                       StringComparison.Ordinal)
                   && IsNumericLiteral(declarator.Initializer?.Value, "0")
                   && IsPostIncrement(declarator.Identifier.ValueText);
        }

        private bool IsPostIncrement(string variableName)
        {
            return _loop.Incrementors.Count is 1
                   && _loop.Incrementors[0] is PostfixUnaryExpressionSyntax increment
                   && increment.IsKind(SyntaxKind.PostIncrementExpression)
                   && increment.Operand is IdentifierNameSyntax operand
                   && string.Equals(operand.Identifier.ValueText, variableName, StringComparison.Ordinal);
        }

        private bool TryReadDeclarations()
        {
            if (!TryReadBoundDeclaration(out var boundStatement))
            {
                return false;
            }

            if (_block is null
                || _boundSymbol is null
                || !HasNoWriteBetween(_block, boundStatement, _loop, _boundSymbol, _model, CancellationToken))
            {
                return false;
            }

            if (_sizeSymbol is null
                || FindLocalDeclaration(_block, _loop, _sizeSymbol, _model, CancellationToken) is not { } sizeDeclaration)
            {
                return false;
            }

            if (!HasNoWriteBetween(_block, sizeDeclaration.Statement, _loop, _sizeSymbol, _model, CancellationToken))
            {
                return false;
            }

            _sizeDeclarator = sizeDeclaration.Declarator;
            return true;
        }

        private bool TryReadBoundDeclaration([NotNullWhen(true)] out LocalDeclarationStatementSyntax? boundStatement)
        {
            boundStatement = null;
            if (_block is null
                || _boundSymbol is null
                || _boundSymbol.Type.SpecialType is not SpecialType.System_Int32)
            {
                return false;
            }

            if (FindLocalDeclaration(_block, _loop, _boundSymbol, _model, CancellationToken) is not { } declaration
                || !TryReadClamp(declaration.Declarator))
            {
                return false;
            }

            boundStatement = declaration.Statement;
            return true;
        }

        private bool TryReadClamp(VariableDeclaratorSyntax declarator)
        {
            if (_boundSymbol is null
                || declarator.Initializer?.Value is not InvocationExpressionSyntax invocation
                || !IsClampInvocation(invocation)
                || !SymbolEqualityComparer.Default.Equals(
                    _boundSymbol,
                    _model.GetDeclaredSymbol(declarator, CancellationToken)))
            {
                return false;
            }

            _sizeSymbol = _model.GetSymbolInfo(
                invocation.ArgumentList.Arguments[SizeArgumentIndex].Expression,
                CancellationToken).Symbol as ILocalSymbol;
            return _sizeSymbol is not null;
        }

        private bool IsClampInvocation(InvocationExpressionSyntax invocation)
        {
            return _model.GetSymbolInfo(invocation, CancellationToken).Symbol is IMethodSymbol method
                   && string.Equals(method.Name, "Clamp", StringComparison.Ordinal)
                   && MetadataTypes.Contains(_types.MathTypes, method.ContainingType)
                   && invocation.ArgumentList.Arguments.Count is ClampArgumentCount
                   && IsNumericLiteral(invocation.ArgumentList.Arguments[MinArgumentIndex].Expression, "0")
                   && invocation.ArgumentList.Arguments[SizeArgumentIndex].Expression is IdentifierNameSyntax;
        }

        private bool TryReadBody()
        {
            if (_loop.Statement is not BlockSyntax body || body.Statements.Count is not StatementCount)
            {
                return false;
            }

            if (!TryReadCancellation(body.Statements[CancellationStatementIndex])
                || !TryReadWrap(body.Statements[WrapStatementIndex])
                || !TryReadCopy(body.Statements[CopyStatementIndex]))
            {
                return false;
            }

            return TryReadDecrement(body.Statements[DecrementStatementIndex]);
        }

        private bool TryReadCancellation(StatementSyntax statement)
        {
            if (statement is not ExpressionStatementSyntax { Expression: InvocationExpressionSyntax invocation }
                || _model.GetSymbolInfo(invocation, CancellationToken).Symbol is not IMethodSymbol method
                || !string.Equals(method.Name, "ThrowIfCancellationRequested", StringComparison.Ordinal)
                || !MetadataTypes.Contains(_types.CancellationTokens, method.ContainingType))
            {
                return false;
            }

            _cancellationReceiver = (invocation.Expression as MemberAccessExpressionSyntax)?.Expression;
            return invocation.ArgumentList.Arguments.Count is 0;
        }

        private bool TryReadWrap(StatementSyntax statement)
        {
            if (_sizeSymbol is null
                || !TryReadWrapCondition(statement, out var indexLeft)
                || GetSingleStatement(((IfStatementSyntax)statement).Statement) is not ExpressionStatementSyntax assignmentStatement
                || !TryReadWrapAssignment(assignmentStatement, out var assignment, out var sizeName))
            {
                return false;
            }

            if (_model.GetSymbolInfo(indexLeft, CancellationToken).Symbol is not ILocalSymbol index
                || !IsSymbol(assignment.Left, index, _model, CancellationToken)
                || !IsSymbol(sizeName, _sizeSymbol, _model, CancellationToken))
            {
                return false;
            }

            _indexSymbol = index;
            _indexName = indexLeft;
            return true;
        }

        private static bool TryReadWrapCondition(
            StatementSyntax statement,
            [NotNullWhen(true)] out IdentifierNameSyntax? indexLeft)
        {
            indexLeft = null;
            if (statement is not IfStatementSyntax { Else: null } ifStatement
                || ifStatement.Condition is not BinaryExpressionSyntax candidate
                || !candidate.IsKind(SyntaxKind.LessThanExpression)
                || candidate.Left is not IdentifierNameSyntax left
                || !IsNumericLiteral(candidate.Right, "0"))
            {
                return false;
            }

            indexLeft = left;
            return true;
        }

        private static bool TryReadWrapAssignment(
            ExpressionStatementSyntax statement,
            [NotNullWhen(true)] out AssignmentExpressionSyntax? assignment,
            [NotNullWhen(true)] out IdentifierNameSyntax? sizeName)
        {
            assignment = null;
            sizeName = null;
            if (statement.Expression is not AssignmentExpressionSyntax candidate
                || !candidate.IsKind(SyntaxKind.SimpleAssignmentExpression)
                || candidate.Left is not IdentifierNameSyntax
                || candidate.Right is not BinaryExpressionSyntax subtract
                || !subtract.IsKind(SyntaxKind.SubtractExpression)
                || subtract.Left is not IdentifierNameSyntax size
                || !IsNumericLiteral(subtract.Right, "1"))
            {
                return false;
            }

            assignment = candidate;
            sizeName = size;
            return true;
        }

        private bool TryReadCopy(StatementSyntax statement)
        {
            if (!TryReadCopyAssignment(
                    statement,
                    out var targetName,
                    out var sourceName,
                    out var destinationIndex,
                    out var sourceIndex)
                || _loopVariable is null
                || _indexSymbol is null)
            {
                return false;
            }

            if (!IsSymbol(destinationIndex, _loopVariable, _model, CancellationToken)
                || !IsSymbol(sourceIndex, _indexSymbol, _model, CancellationToken)
                || !IsListToArray(sourceName, targetName))
            {
                return false;
            }

            _targetName = targetName;
            _sourceName = sourceName;
            _targetSymbol = _model.GetSymbolInfo(targetName, CancellationToken).Symbol as ILocalSymbol;
            _sourceSymbol = _model.GetSymbolInfo(sourceName, CancellationToken).Symbol;
            return _targetSymbol is not null && _sourceSymbol is not null;
        }

        private static bool TryReadCopyAssignment(
            StatementSyntax statement,
            [NotNullWhen(true)] out IdentifierNameSyntax? target,
            [NotNullWhen(true)] out IdentifierNameSyntax? source,
            [NotNullWhen(true)] out IdentifierNameSyntax? targetIndex,
            [NotNullWhen(true)] out IdentifierNameSyntax? sourceIndex)
        {
            target = null;
            source = null;
            targetIndex = null;
            sourceIndex = null;
            return statement is ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax candidate }
                   && candidate.IsKind(SyntaxKind.SimpleAssignmentExpression)
                   && TryGetElement(candidate.Left, out target, out targetIndex)
                   && TryGetElement(candidate.Right, out source, out sourceIndex);
        }

        private bool IsListToArray(IdentifierNameSyntax sourceName, IdentifierNameSyntax targetName)
        {
            return _model.GetTypeInfo(sourceName, CancellationToken).Type is INamedTypeSymbol sourceType
                   && MetadataTypes.ContainsOriginalDefinition(_types.ListTypes, sourceType)
                   && sourceType.TypeArguments.Length is 1
                   && _model.GetTypeInfo(targetName, CancellationToken).Type is IArrayTypeSymbol targetType
                   && SymbolEqualityComparer.Default.Equals(sourceType.TypeArguments[0], targetType.ElementType);
        }

        private bool TryReadDecrement(StatementSyntax statement)
        {
            if (statement is not ExpressionStatementSyntax expressionStatement || _indexSymbol is null)
            {
                return false;
            }

            var operand = DecrementOperand(expressionStatement.Expression);
            return operand is not null
                   && IsSymbol(operand, _indexSymbol, _model, CancellationToken);
        }

        private static ExpressionSyntax? DecrementOperand(ExpressionSyntax expression)
        {
            if (expression is PostfixUnaryExpressionSyntax postfix
                && postfix.IsKind(SyntaxKind.PostDecrementExpression))
            {
                return postfix.Operand;
            }

            if (expression is PrefixUnaryExpressionSyntax prefix
                && prefix.IsKind(SyntaxKind.PreDecrementExpression))
            {
                return prefix.Operand;
            }

            return expression is AssignmentExpressionSyntax assignment
                   && assignment.IsKind(SyntaxKind.SubtractAssignmentExpression)
                   && IsNumericLiteral(assignment.Right, "1")
                ? assignment.Left
                : null;
        }
    }
}
