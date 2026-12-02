using System;
using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Design;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(DirectHttpClientInstantiationCodeFixProvider))]
[Shared]
public sealed class DirectHttpClientInstantiationCodeFixProvider : E128CodeFixProviderBase
{
    private const string FactoryInterfaceName = "IHttpClientFactory";
    private const string FactoryMetadataName = "System.Net.Http.IHttpClientFactory";
    private const string QualifiedFactoryName = "global::System.Net.Http.IHttpClientFactory";
    private const string DefaultFieldName = "_httpClientFactory";

    public override ImmutableArray<string> FixableDiagnosticIds =>
        [DirectHttpClientInstantiationAnalyzer.DiagnosticId];

    /// <summary>
    ///     The fix adds a named field and a constructor parameter to the type. Two fixes in one type
    ///     would each add them, so a batch fix-all is not offered.
    /// </summary>
    public override FixAllProvider? GetFixAllProvider()
    {
        return null;
    }

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        var node = root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true);

        if (node is not ObjectCreationExpressionSyntax creation
            || creation.Initializer is not null
            || FixSyntax.IsInStaticMember(creation)
            || GetInstanceOwner(creation) is not { } classDecl)
        {
            return;
        }

        var model = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (model is null || CreatePlan(model, creation, classDecl, context.CancellationToken) is not { } plan)
        {
            return;
        }

        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Replace with IHttpClientFactory.CreateClient()",
            nameof(DirectHttpClientInstantiationCodeFixProvider),
            ct => ApplyFixAsync(context.Document, creation, plan, ct));
    }

    private static ClassDeclarationSyntax? GetInstanceOwner(ObjectCreationExpressionSyntax creation)
    {
        var member = creation.Ancestors().OfType<MemberDeclarationSyntax>().FirstOrDefault();
        if (member?.Parent is not ClassDeclarationSyntax owner || HasStaticFunctionBetween(creation, member))
        {
            return null;
        }

        return RunsWithInstance(member, creation) ? owner : null;
    }

    private static bool RunsWithInstance(MemberDeclarationSyntax member, SyntaxNode creation)
    {
        return member switch
        {
            MethodDeclarationSyntax method => !method.Modifiers.Any(SyntaxKind.StaticKeyword),
            ConstructorDeclarationSyntax constructor => !constructor.Modifiers.Any(SyntaxKind.StaticKeyword)
                && !IsInside(creation, constructor.Initializer),
            PropertyDeclarationSyntax property => !property.Modifiers.Any(SyntaxKind.StaticKeyword)
                && !IsInside(creation, property.Initializer),
            IndexerDeclarationSyntax => true,
            _ => false
        };
    }

    private static bool IsInside(SyntaxNode node, SyntaxNode? container)
    {
        return container is not null && container.Span.Contains(node.Span);
    }

    private static bool HasStaticFunctionBetween(SyntaxNode creation, SyntaxNode member)
    {
        return creation.Ancestors()
            .TakeWhile(ancestor => ancestor != member)
            .Any(static ancestor => ancestor switch
            {
                AnonymousFunctionExpressionSyntax anonymous => anonymous.Modifiers.Any(SyntaxKind.StaticKeyword),
                LocalFunctionStatementSyntax local => local.Modifiers.Any(SyntaxKind.StaticKeyword),
                _ => false
            });
    }

    private static FixPlan? CreatePlan(
        SemanticModel model,
        ObjectCreationExpressionSyntax creation,
        ClassDeclarationSyntax classDecl,
        CancellationToken cancellationToken)
    {
        if (classDecl.ParameterList is not null
            || model.Compilation.GetTypeByMetadataName(FactoryMetadataName) is not { } factoryType
            || model.GetDeclaredSymbol(classDecl, cancellationToken) is not { } classSymbol
            || CanBaseConstructorReachDerivedCode(classSymbol))
        {
            return null;
        }

        var position = classDecl.OpenBraceToken.Span.End;
        var factoryTypeSyntax = BuildFactoryTypeSyntax(model, position, factoryType);

        var existing = FindExistingFactoryField(classSymbol, factoryType);
        if (existing is not null)
        {
            return IsSafeToReuse(model, creation, classSymbol, existing, cancellationToken)
                ? new FixPlan(existing.Name, factoryTypeSyntax, addMembers: false)
                : null;
        }

        var canAddMembers = creation.FirstAncestorOrSelf<ConstructorDeclarationSyntax>() is null
            && model.LookupSymbols(creation.SpanStart, null, DefaultFieldName).IsEmpty
            && CanInjectThroughConstructor(model, classDecl, classSymbol, cancellationToken);

        return canAddMembers
            ? new FixPlan(DefaultFieldName, factoryTypeSyntax, addMembers: true)
            : null;
    }

    private static bool IsSafeToReuse(
        SemanticModel model,
        SyntaxNode creation,
        INamedTypeSymbol classSymbol,
        IFieldSymbol field,
        CancellationToken cancellationToken)
    {
        var visible = model.LookupSymbols(creation.SpanStart, null, field.Name);

        return visible.Length is 1
            && SymbolEqualityComparer.Default.Equals(visible[0], field)
            && IsAssignedBeforeAnyOtherWork(model, classSymbol, field, cancellationToken);
    }

    private static TypeSyntax BuildFactoryTypeSyntax(SemanticModel model, int position, INamedTypeSymbol factoryType)
    {
        var visible = model.LookupNamespacesAndTypes(position, null, FactoryInterfaceName);
        var isUnambiguous = visible.Length is 1 && SymbolEqualityComparer.Default.Equals(visible[0], factoryType);

        return isUnambiguous
            ? SyntaxFactory.IdentifierName(FactoryInterfaceName)
            : SyntaxFactory.ParseTypeName(QualifiedFactoryName);
    }

    private static IFieldSymbol? FindExistingFactoryField(INamedTypeSymbol classSymbol, INamedTypeSymbol factoryType)
    {
        return classSymbol.GetMembers()
            .OfType<IFieldSymbol>()
            .FirstOrDefault(field => !field.IsStatic
                && !field.IsImplicitlyDeclared
                && field.NullableAnnotation is not NullableAnnotation.Annotated
                && SymbolEqualityComparer.Default.Equals(field.Type, factoryType));
    }

    private static bool CanBaseConstructorReachDerivedCode(INamedTypeSymbol classSymbol)
    {
        if (classSymbol.BaseType is null or { SpecialType: SpecialType.System_Object })
        {
            return false;
        }

        return !classSymbol.IsSealed
            || classSymbol.GetMembers().Any(static member => member.IsOverride)
            || classSymbol.AllInterfaces.Any(@interface => @interface.GetMembers().Any(interfaceMember =>
                SymbolEqualityComparer.Default.Equals(
                    classSymbol.FindImplementationForInterfaceMember(interfaceMember)?.ContainingType,
                    classSymbol)));
    }

    private static bool IsAssignedBeforeAnyOtherWork(
        SemanticModel model,
        INamedTypeSymbol classSymbol,
        IFieldSymbol field,
        CancellationToken cancellationToken)
    {
        var constructors = classSymbol.InstanceConstructors.Where(static c => !c.IsImplicitlyDeclared).ToList();
        return constructors.Count > 0
            && constructors.TrueForAll(constructor => AssignsFieldFirst(model, constructor, field, cancellationToken));
    }

    private static bool AssignsFieldFirst(
        SemanticModel model,
        IMethodSymbol constructor,
        IFieldSymbol field,
        CancellationToken cancellationToken)
    {
        if (constructor.DeclaringSyntaxReferences.Length is not 1
            || constructor.DeclaringSyntaxReferences[0].GetSyntax(cancellationToken) is not ConstructorDeclarationSyntax syntax
            || syntax.SyntaxTree != model.SyntaxTree)
        {
            return false;
        }

        return syntax.Initializer?.IsKind(SyntaxKind.ThisConstructorInitializer) is true
            || AssignsFieldBeforeOtherWork(model, syntax, field, cancellationToken);
    }

    private static bool AssignsFieldBeforeOtherWork(
        SemanticModel model,
        ConstructorDeclarationSyntax syntax,
        IFieldSymbol field,
        CancellationToken cancellationToken)
    {
        foreach (var statement in syntax.Body?.Statements ?? default)
        {
            if (GetAssignment(statement) is not { } assignment || !IsOwnMember(assignment.Left))
            {
                return false;
            }

            if (IsField(model, assignment.Left, field, cancellationToken))
            {
                return IsParameterValue(model, assignment.Right, cancellationToken);
            }

            if (!IsInertFieldAssignment(model, assignment, cancellationToken))
            {
                return false;
            }
        }

        return false;
    }

    private static bool IsOwnMember(ExpressionSyntax expression)
    {
        return expression is IdentifierNameSyntax or MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax };
    }

    private static bool IsParameterValue(
        SemanticModel model,
        ExpressionSyntax value,
        CancellationToken cancellationToken)
    {
        var candidate = value is BinaryExpressionSyntax { RawKind: (int)SyntaxKind.CoalesceExpression, Right: ThrowExpressionSyntax } coalesce
            ? coalesce.Left
            : value;

        return model.GetSymbolInfo(candidate, cancellationToken).Symbol is IParameterSymbol;
    }

    private static AssignmentExpressionSyntax? GetAssignment(StatementSyntax statement)
    {
        return statement is ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax assignment }
            && assignment.IsKind(SyntaxKind.SimpleAssignmentExpression)
                ? assignment
                : null;
    }

    private static bool IsField(
        SemanticModel model,
        ExpressionSyntax expression,
        IFieldSymbol field,
        CancellationToken cancellationToken)
    {
        return SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(expression, cancellationToken).Symbol, field);
    }

    private static bool IsInertFieldAssignment(
        SemanticModel model,
        AssignmentExpressionSyntax assignment,
        CancellationToken cancellationToken)
    {
        return model.GetSymbolInfo(assignment.Left, cancellationToken).Symbol is IFieldSymbol
            && (assignment.Right.IsKind(SyntaxKind.NumericLiteralExpression)
                || assignment.Right.IsKind(SyntaxKind.StringLiteralExpression)
                || model.GetSymbolInfo(assignment.Right, cancellationToken).Symbol is IParameterSymbol);
    }

    private static bool CanInjectThroughConstructor(
        SemanticModel model,
        ClassDeclarationSyntax classDecl,
        INamedTypeSymbol classSymbol,
        CancellationToken cancellationToken)
    {
        var constructors = classSymbol.InstanceConstructors.Where(static c => !c.IsImplicitlyDeclared).ToList();

        switch (constructors.Count)
        {
            case 0:
                return HasCallableBaseConstructor(model, classSymbol);
            case 1:
                return IsInjectableConstructor(model, FindPublicConstructorSyntax(classDecl), constructors[0], cancellationToken);
            default:
                return false;
        }
    }

    private static bool IsInjectableConstructor(
        SemanticModel model,
        ConstructorDeclarationSyntax? syntax,
        IMethodSymbol constructor,
        CancellationToken cancellationToken)
    {
        return syntax is { Body: not null }
            && SymbolEqualityComparer.Default.Equals(model.GetDeclaredSymbol(syntax, cancellationToken), constructor)
            && !constructor.Parameters.Any(static parameter => parameter.IsOptional || parameter.IsParams)
            && !MentionsName(syntax, TrimLeadingUnderscore(DefaultFieldName));
    }

    private static bool HasCallableBaseConstructor(SemanticModel model, INamedTypeSymbol classSymbol)
    {
        var baseType = classSymbol.BaseType;
        if (baseType is null || baseType.SpecialType is SpecialType.System_Object)
        {
            return true;
        }

        return baseType.InstanceConstructors.Any(constructor =>
            model.Compilation.IsSymbolAccessibleWithin(constructor, classSymbol)
            && constructor.Parameters.All(static parameter => parameter.IsOptional || parameter.IsParams));
    }

    private static bool MentionsName(SyntaxNode node, string name)
    {
        return node.DescendantTokens().Any(token =>
            token.IsKind(SyntaxKind.IdentifierToken) && string.Equals(token.ValueText, name, StringComparison.Ordinal));
    }

    private static ConstructorDeclarationSyntax? FindPublicConstructorSyntax(ClassDeclarationSyntax classDecl)
    {
        return classDecl.Members
            .OfType<ConstructorDeclarationSyntax>()
            .FirstOrDefault(IsPublicInstanceConstructor);
    }

    private static bool IsPublicInstanceConstructor(ConstructorDeclarationSyntax constructor)
    {
        return constructor.Modifiers.Any(SyntaxKind.PublicKeyword)
            && !constructor.Modifiers.Any(SyntaxKind.StaticKeyword);
    }

    private static async Task<Document> ApplyFixAsync(
        Document document,
        ObjectCreationExpressionSyntax creation,
        FixPlan plan,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null)
        {
            return document;
        }

        var replacement = SyntaxFactory.InvocationExpression(
            SyntaxFactory.MemberAccessExpression(
                SyntaxKind.SimpleMemberAccessExpression,
                SyntaxFactory.IdentifierName(plan.FieldName),
                SyntaxFactory.IdentifierName("CreateClient")));

        var annotation = new SyntaxAnnotation("E128004Fix");
        replacement = replacement.WithAdditionalAnnotations(annotation)
            .WithTriviaFrom(creation);

        var newRoot = root.ReplaceNode(creation, replacement);

        if (!plan.AddMembers)
        {
            return document.WithSyntaxRoot(newRoot);
        }

        var newClassDecl = newRoot.GetAnnotatedNodes(annotation)
            .FirstOrDefault()
            ?.FirstAncestorOrSelf<ClassDeclarationSyntax>();

        if (newClassDecl is null)
        {
            return document.WithSyntaxRoot(newRoot);
        }

        var updatedClass = AddFieldAndConstructorParameter(newClassDecl, plan);
        newRoot = newRoot.ReplaceNode(newClassDecl, updatedClass);

        return document.WithSyntaxRoot(newRoot);
    }

    private static ClassDeclarationSyntax AddFieldAndConstructorParameter(
        ClassDeclarationSyntax classDecl,
        FixPlan plan)
    {
        var parameterName = TrimLeadingUnderscore(plan.FieldName);

        var fieldDecl = SyntaxFactory.FieldDeclaration(
                SyntaxFactory.VariableDeclaration(plan.FactoryType)
                    .WithVariables(SyntaxFactory.SingletonSeparatedList(
                        SyntaxFactory.VariableDeclarator(plan.FieldName))))
            .WithModifiers(SyntaxFactory.TokenList(
                SyntaxFactory.Token(SyntaxKind.PrivateKeyword),
                SyntaxFactory.Token(SyntaxKind.ReadOnlyKeyword)))
            .WithTrailingTrivia(SyntaxFactory.LineFeed);

        var existingCtor = FindPublicConstructorSyntax(classDecl);

        return existingCtor is not null
            ? AddToExistingConstructor(classDecl, existingCtor, fieldDecl, plan, parameterName)
            : AddNewConstructor(classDecl, fieldDecl, plan, parameterName);
    }

    private static ClassDeclarationSyntax AddToExistingConstructor(
        ClassDeclarationSyntax classDecl,
        ConstructorDeclarationSyntax existingCtor,
        FieldDeclarationSyntax fieldDecl,
        FixPlan plan,
        string parameterName)
    {
        var newParam = SyntaxFactory.Parameter(SyntaxFactory.Identifier(parameterName))
            .WithType(plan.FactoryType)
            .WithLeadingTrivia(SyntaxFactory.Space);

        var newParamList = existingCtor.ParameterList.AddParameters(newParam);

        var assignment = SyntaxFactory.ExpressionStatement(
            SyntaxFactory.AssignmentExpression(
                SyntaxKind.SimpleAssignmentExpression,
                SyntaxFactory.IdentifierName(plan.FieldName),
                SyntaxFactory.IdentifierName(parameterName)));

        var newBody = existingCtor.Body is not null
            ? existingCtor.Body.WithStatements(existingCtor.Body.Statements.Insert(0, assignment))
            : SyntaxFactory.Block(assignment);

        var newCtor = existingCtor
            .WithParameterList(newParamList)
            .WithBody(newBody);

        var classWithField = InsertFieldBeforeConstructor(classDecl, fieldDecl, existingCtor);
        return classWithField.ReplaceNode(
            classWithField.Members.OfType<ConstructorDeclarationSyntax>().First(IsPublicInstanceConstructor),
            newCtor);
    }

    private static ClassDeclarationSyntax AddNewConstructor(
        ClassDeclarationSyntax classDecl,
        FieldDeclarationSyntax fieldDecl,
        FixPlan plan,
        string parameterName)
    {
        var className = classDecl.Identifier.ValueText;

        var param = SyntaxFactory.Parameter(SyntaxFactory.Identifier(parameterName))
            .WithType(plan.FactoryType);

        var assignment = SyntaxFactory.ExpressionStatement(
            SyntaxFactory.AssignmentExpression(
                SyntaxKind.SimpleAssignmentExpression,
                SyntaxFactory.IdentifierName(plan.FieldName),
                SyntaxFactory.IdentifierName(parameterName)));

        var ctor = SyntaxFactory.ConstructorDeclaration(className)
            .WithModifiers(SyntaxFactory.TokenList(SyntaxFactory.Token(SyntaxKind.PublicKeyword)))
            .WithParameterList(SyntaxFactory.ParameterList(
                SyntaxFactory.SingletonSeparatedList(param)))
            .WithBody(SyntaxFactory.Block(assignment))
            .WithLeadingTrivia(SyntaxFactory.LineFeed)
            .WithTrailingTrivia(SyntaxFactory.LineFeed);

        var firstMethodIndex = -1;
        for (var i = 0; i < classDecl.Members.Count; i++)
        {
            if (classDecl.Members[i] is MethodDeclarationSyntax)
            {
                firstMethodIndex = i;
                break;
            }
        }

        if (firstMethodIndex >= 0)
        {
            var members = classDecl.Members
                .Insert(firstMethodIndex, ctor)
                .Insert(firstMethodIndex, fieldDecl);
            return classDecl.WithMembers(members);
        }

        return classDecl.AddMembers(fieldDecl, ctor);
    }

    private static ClassDeclarationSyntax InsertFieldBeforeConstructor(
        ClassDeclarationSyntax classDecl,
        FieldDeclarationSyntax fieldDecl,
        ConstructorDeclarationSyntax existingCtor)
    {
        var ctorIndex = classDecl.Members.IndexOf(existingCtor);
        if (ctorIndex < 0)
        {
            return classDecl.AddMembers(fieldDecl);
        }

        var members = classDecl.Members.Insert(ctorIndex, fieldDecl);
        return classDecl.WithMembers(members);
    }

    private static string TrimLeadingUnderscore(string name)
    {
        return name.Length > 1 && name[0] == '_'
            ? name.Substring(1)
            : name;
    }

    private sealed class FixPlan
    {
        internal FixPlan(string fieldName, TypeSyntax factoryType, bool addMembers)
        {
            FieldName = fieldName;
            FactoryType = factoryType;
            AddMembers = addMembers;
        }

        internal string FieldName { get; }

        internal TypeSyntax FactoryType { get; }

        internal bool AddMembers { get; }
    }
}
