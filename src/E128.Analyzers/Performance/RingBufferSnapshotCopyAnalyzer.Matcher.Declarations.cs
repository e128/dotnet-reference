using System;
using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Performance;

public sealed partial class RingBufferSnapshotCopyAnalyzer
{
    private sealed partial class Matcher
    {
        private bool TryReadInitialBase()
        {
            if (_block is null || _indexSymbol is null)
            {
                return false;
            }

            if (FindLocalDeclaration(_block, _loop, _indexSymbol, _model, CancellationToken) is not { } declaration
                || !IsStatementBeforeLoop(declaration.Statement)
                || !TryReadIndexInitializer(declaration.Declarator))
            {
                return false;
            }

            return TryReadSourceAndTargetDeclarations();
        }

        private bool IsStatementBeforeLoop(StatementSyntax statement)
        {
            if (_block is null)
            {
                return false;
            }

            var loopIndex = _block.Statements.IndexOf(_loop);
            var declarationIndex = _block.Statements.IndexOf(statement);
            return declarationIndex >= 0 && declarationIndex == loopIndex - 1;
        }

        private bool TryReadIndexInitializer(VariableDeclaratorSyntax declarator)
        {
            if (declarator.Initializer?.Value is not BinaryExpressionSyntax subtract
                || !subtract.IsKind(SyntaxKind.SubtractExpression)
                || !IsNumericLiteral(subtract.Right, "1")
                || !IsSimpleFieldOrLocalExpression(subtract.Left))
            {
                return false;
            }

            _initialBase = subtract.Left;
            return true;
        }

        private bool TryReadSourceAndTargetDeclarations()
        {
            if (_block is null
                || _sourceName is null
                || _targetName is null
                || _sourceSymbol is null
                || _targetSymbol is null)
            {
                return false;
            }

            return TryReadSourceDeclaration()
                   && TryReadSizeDeclaration()
                   && TryReadTargetInitialization();
        }

        private bool TryReadSourceDeclaration()
        {
            if (_sourceName is null
                || _model.GetTypeInfo(_sourceName, CancellationToken).Type is not INamedTypeSymbol sourceType
                || !MetadataTypes.ContainsOriginalDefinition(_types.ListTypes, sourceType))
            {
                return false;
            }

            if (_sourceSymbol is not ILocalSymbol || _block is null)
            {
                return _sourceSymbol is IFieldSymbol;
            }

            return FindLocalDeclaration(_block, _loop, _sourceSymbol, _model, CancellationToken) is { } declaration
                   && declaration.Declarator.Initializer?.Value is not null
                   && HasNoWriteBetween(
                       _block,
                       declaration.Statement,
                       _loop,
                       _sourceSymbol,
                       _model,
                       CancellationToken);
        }

        private bool TryReadSizeDeclaration()
        {
            if (_sizeDeclarator is null || _sourceSymbol is null)
            {
                return false;
            }

            return _sizeDeclarator.Initializer?.Value is MemberAccessExpressionSyntax countAccess
                   && string.Equals(countAccess.Name.Identifier.ValueText, "Count", StringComparison.Ordinal)
                   && countAccess.Expression is IdentifierNameSyntax sourceReference
                   && IsSymbol(sourceReference, _sourceSymbol, _model, CancellationToken)
                   && _model.GetDeclaredSymbol(_sizeDeclarator, CancellationToken) is ILocalSymbol
                   {
                       Type.SpecialType: SpecialType.System_Int32
                   };
        }

        private bool TryReadTargetInitialization()
        {
            if (_block is null || _targetSymbol is null)
            {
                return false;
            }

            if (!FindTargetInitialization(_block, out var initializationStatement, out var assignment))
            {
                return false;
            }

            return HasNoWriteBetween(
                _block,
                initializationStatement,
                _loop,
                _targetSymbol,
                _model,
                CancellationToken,
                assignment);
        }

        private bool FindTargetInitialization(
            BlockSyntax block,
            [NotNullWhen(true)] out StatementSyntax? initializationStatement,
            out AssignmentExpressionSyntax? initializationAssignment)
        {
            initializationStatement = null;
            initializationAssignment = null;
            foreach (var statement in block.Statements)
            {
                if (statement == _loop)
                {
                    break;
                }

                if (IsTargetInitialization(statement, out var assignment))
                {
                    initializationStatement = statement;
                    initializationAssignment = assignment;
                }
            }

            return initializationStatement is not null;
        }

        private bool IsTargetInitialization(StatementSyntax statement, out AssignmentExpressionSyntax? assignment)
        {
            return IsTargetDeclarationInitialization(statement, out assignment)
                   || IsTargetAssignmentInitialization(statement, out assignment);
        }

        private bool IsTargetDeclarationInitialization(StatementSyntax statement, out AssignmentExpressionSyntax? assignment)
        {
            assignment = null;
            if (statement is not LocalDeclarationStatementSyntax local)
            {
                return false;
            }

            foreach (var declarator in local.Declaration.Variables)
            {
                if (SymbolEqualityComparer.Default.Equals(
                        _targetSymbol,
                        _model.GetDeclaredSymbol(declarator, CancellationToken))
                    && declarator.Initializer?.Value is { } value
                    && IsArrayWithBound(value))
                {
                    return true;
                }
            }

            return false;
        }

        private bool IsTargetAssignmentInitialization(StatementSyntax statement, out AssignmentExpressionSyntax? assignment)
        {
            assignment = null;
            if (statement is not ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax candidate }
                || !candidate.IsKind(SyntaxKind.SimpleAssignmentExpression)
                || candidate.Left is not IdentifierNameSyntax left
                || !SymbolEqualityComparer.Default.Equals(
                    _targetSymbol,
                    _model.GetSymbolInfo(left, CancellationToken).Symbol))
            {
                return false;
            }

            if (!IsArrayWithBound(candidate.Right))
            {
                return false;
            }

            assignment = candidate;
            return true;
        }

        private bool IsArrayWithBound(ExpressionSyntax expression)
        {
            return _boundSymbol is not null
                   && expression is ArrayCreationExpressionSyntax { Type.RankSpecifiers.Count: SingleArrayRank } creation
                   && creation.Type.RankSpecifiers[0].Sizes.Count is 1
                   && creation.Type.RankSpecifiers[0].Sizes[0] is IdentifierNameSyntax size
                   && IsSymbol(size, _boundSymbol, _model, CancellationToken);
        }

        private bool IsSimpleFieldOrLocalExpression(ExpressionSyntax expression)
        {
            ISymbol? symbol;
            if (expression is MemberAccessExpressionSyntax member
                && member.Expression is ThisExpressionSyntax or IdentifierNameSyntax)
            {
                symbol = _model.GetSymbolInfo(member, CancellationToken).Symbol;
            }
            else if (expression is IdentifierNameSyntax identifier)
            {
                symbol = _model.GetSymbolInfo(identifier, CancellationToken).Symbol;
            }
            else
            {
                return false;
            }

            return symbol is IFieldSymbol or ILocalSymbol;
        }
    }
}
