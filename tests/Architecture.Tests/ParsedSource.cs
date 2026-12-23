using Microsoft.CodeAnalysis;

namespace Architecture.Tests;

/// <summary>
///     One parsed source file. <see cref="DisplayName" /> is the repository-relative path that a
///     failure message prints.
/// </summary>
internal sealed record ParsedSource(string DisplayName, SyntaxNode Root);
