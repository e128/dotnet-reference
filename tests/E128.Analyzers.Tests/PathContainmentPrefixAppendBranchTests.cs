using System.Threading.Tasks;
using E128.Analyzers.Security;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class PathContainmentPrefixAppendBranchTests
{
    private const string Usings = """
                                  using System;
                                  using System.IO;


                                  """;

    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<PathContainmentPrefixAnalyzer>(Usings + code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheAppendSitsInAClosureThatHoldsTheUse()
    {
        return VerifyAsync("""
                           class C
                           {
                               void Run(FileInfo file, string a, string b, string c)
                               {
                                   Func<bool> lambda = () =>
                                   {
                                       a += Path.DirectorySeparatorChar;
                                       return file.FullName.StartsWith(a);
                                   };
                                   Func<bool> anonymous = delegate
                                   {
                                       b += Path.DirectorySeparatorChar;
                                       return file.FullName.StartsWith(b);
                                   };

                                   bool Local()
                                   {
                                       c += Path.DirectorySeparatorChar;
                                       return file.FullName.StartsWith(c);
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheAppendSitsInAClosureWithoutTheUse()
    {
        return VerifyAsync("""
                           class C
                           {
                               void Run(FileInfo file, string root, string other)
                               {
                                   Action grow = () => { root += Path.DirectorySeparatorChar; };
                                   void Grow() { other += Path.DirectorySeparatorChar; }
                                   grow();
                                   Grow();
                                   if ([|file.FullName.StartsWith(root)|]) { }
                                   if ([|file.FullName.StartsWith(other)|]) { }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheAppendSitsInALoopOrAConditionalExpression()
    {
        return VerifyAsync("""
                           class C
                           {
                               void Run(FileInfo file, string a, string b, bool flag)
                               {
                                   while (flag)
                                   {
                                       a += Path.DirectorySeparatorChar;
                                       flag = false;
                                   }

                                   _ = flag ? (b += Path.DirectorySeparatorChar) : b;
                                   if ([|file.FullName.StartsWith(a)|]) { }
                                   if ([|file.FullName.StartsWith(b)|]) { }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheAppendSitsInAPropertyAccessor()
    {
        return VerifyAsync("""
                           class C
                           {
                               private readonly FileInfo _file = new("x");

                               bool Inside
                               {
                                   get
                                   {
                                       var root = "/data";
                                       root += Path.DirectorySeparatorChar;
                                       return _file.FullName.StartsWith(root);
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAnIfStatementGuardsTheAppend()
    {
        return VerifyAsync("""
                           class C
                           {
                               void Run(FileInfo file, string a, string b, string c, string d, string e)
                               {
                                   if (Path.EndsInDirectorySeparator(a)) { } else { a += Path.DirectorySeparatorChar; }
                                   if (!Path.EndsInDirectorySeparator(b)) { b += Path.DirectorySeparatorChar; } else ;
                                   if (!Path.EndsInDirectorySeparator(c)) { c += Path.DirectorySeparatorChar; } else { Console.WriteLine(c); }
                                   if (!d.EndsWith(Path.DirectorySeparatorChar)) { d += Path.DirectorySeparatorChar; }
                                   if (!Path.EndsInDirectorySeparator(e)) { e += Path.DirectorySeparatorChar; } else { }
                                   if (file.FullName.StartsWith(a)) { }
                                   if (file.FullName.StartsWith(b)) { }
                                   if (file.FullName.StartsWith(c)) { }
                                   if (file.FullName.StartsWith(d)) { }
                                   if (file.FullName.StartsWith(e)) { }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheIfStatementDoesNotGuardTheAppend()
    {
        return VerifyAsync("""
                           class C
                           {
                               void Run(FileInfo file, string c, string e, string f, string g, string h, string other, bool flag)
                               {
                                   if (!Path.EndsInDirectorySeparator(c)) { c += Path.DirectorySeparatorChar; } else { c = "/absolute"; }
                                   if (flag) { e += Path.DirectorySeparatorChar; }
                                   if (!flag) { f += Path.DirectorySeparatorChar; }
                                   if (!other.EndsWith('/')) { g += '/'; }
                                   if ("lit".EndsWith('/')) { h += '/'; }
                                   if ([|file.FullName.StartsWith(c)|]) { }
                                   if ([|file.FullName.StartsWith(e)|]) { }
                                   if ([|file.FullName.StartsWith(f)|]) { }
                                   if ([|file.FullName.StartsWith(g)|]) { }
                                   if ([|file.FullName.StartsWith(h)|]) { }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheAppendedValueIsASeparator()
    {
        return VerifyAsync("""
                           static class Sep
                           {
                               public static readonly char DirectorySeparatorChar = '/';
                           }

                           class C
                           {
                               void Run(FileInfo file, string a, string b, string c, string d, string e)
                               {
                                   a += '/';
                                   b += '\\';
                                   c += "\\";
                                   d += "/";
                                   e += Sep.DirectorySeparatorChar;
                                   if (file.FullName.StartsWith(a)) { }
                                   if (file.FullName.StartsWith(b)) { }
                                   if (file.FullName.StartsWith(c)) { }
                                   if (file.FullName.StartsWith(d)) { }
                                   if (file.FullName.StartsWith(e)) { }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheAppendedValueIsNotASeparator()
    {
        return VerifyAsync("""
                           static class BadSep
                           {
                               public static readonly char DirectorySeparatorChar = 'x';
                           }

                           class C
                           {
                               void Run(FileInfo file, string a, string b, string c, string d, string e)
                               {
                                   a += 'x';
                                   b += "x";
                                   c += 5;
                                   d += Path.PathSeparator;
                                   e += BadSep.DirectorySeparatorChar;
                                   if ([|file.FullName.StartsWith(a)|]) { }
                                   if ([|file.FullName.StartsWith(b)|]) { }
                                   if ([|file.FullName.StartsWith(c)|]) { }
                                   if ([|file.FullName.StartsWith(d)|]) { }
                                   if ([|file.FullName.StartsWith(e)|]) { }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAConditionalChoosesASeparatedRoot()
    {
        return VerifyAsync("""
                           class C
                           {
                               void Run(FileInfo file, string root, bool flag)
                               {
                                   var a = Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar;
                                   var b = !Path.EndsInDirectorySeparator(root) ? root + Path.DirectorySeparatorChar : root;
                                   var c = flag ? "/a/" : "/b/";
                                   if (file.FullName.StartsWith(a)) { }
                                   if (file.FullName.StartsWith(b)) { }
                                   if (file.FullName.StartsWith(c)) { }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAConditionalCanChooseABareRoot()
    {
        return VerifyAsync("""
                           class C
                           {
                               void Run(FileInfo file, string root, bool flag)
                               {
                                   var d = flag ? root + Path.DirectorySeparatorChar : root;
                                   var e = flag ? "/a/" : root;
                                   var f = !Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar;
                                   if ([|file.FullName.StartsWith(d)|]) { }
                                   if ([|file.FullName.StartsWith(e)|]) { }
                                   if ([|file.FullName.StartsWith(f)|]) { }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAParameterIsAppendedOrReassignedWithASeparator()
    {
        return VerifyAsync("""
                           class C
                           {
                               void Run(FileInfo file, string a, string b)
                               {
                                   a += Path.DirectorySeparatorChar;
                                   b = b + Path.DirectorySeparatorChar;
                                   if (file.FullName.StartsWith(a)) { }
                                   if (file.FullName.StartsWith(b)) { }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ChecksEveryWrite_WhenTheRootIsAFieldOrProperty()
    {
        return VerifyAsync("""
                           class C
                           {
                               private string _root = "/data/";
                               private string _other = "x";
                               private string _empty;
                               private int _count;

                               private string Safe { get; set; } = "/safe/";

                               private string Loose { get; set; } = "/safe/";

                               void Set(string value)
                               {
                                   _root = "/other/";
                                   _other = value;
                                   _count += 1;
                                   Safe = "/next/";
                                   Loose = value;
                               }

                               void Run(FileInfo file)
                               {
                                   if (file.FullName.StartsWith(_root)) { }
                                   if (file.FullName.StartsWith(Safe)) { }
                                   if ([|file.FullName.StartsWith(Loose)|]) { }
                                   if ([|file.FullName.StartsWith(_empty)|]) { }
                               }
                           }
                           """);
    }
}
