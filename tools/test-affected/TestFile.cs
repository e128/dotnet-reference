using System.Collections.Immutable;

namespace TestAffected;

internal sealed class TestFile
{
    internal TestFile(string path, ImmutableArray<string> classes)
    {
        Path = path.Replace('\\', '/');
        Name = System.IO.Path.GetFileNameWithoutExtension(path);
        Classes = classes;
    }

    internal string Path { get; }

    internal string Name { get; }

    internal ImmutableArray<string> Classes { get; }
}
