using System;
using System.IO;

namespace E128.Analyzers.Tests;

/// <summary>
///     Locates the repository root from the test output directory. Every repository-level test in this
///     assembly reads the same root, so the marker file and the failure text exist once.
/// </summary>
internal static class RepositoryRoot
{
    private const string MarkerFile = "E128.Reference.slnx";

    internal static string Path { get; } = Find();

    private static string Find()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(System.IO.Path.Combine(directory.FullName, MarkerFile)))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException($"Cannot find {MarkerFile} above {AppContext.BaseDirectory}.");
    }
}
