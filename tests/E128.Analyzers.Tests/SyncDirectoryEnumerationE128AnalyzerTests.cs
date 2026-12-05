using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class SyncDirectoryEnumerationE128AnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task AsyncMethod_DirectoryInfoGetFiles_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<SyncDirectoryEnumerationAnalyzer>("""
                           using System.IO;
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M(DirectoryInfo directory)
                               {
                                   {|E128274:directory.GetFiles()|};
                                   await Task.Yield();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AsyncMethod_StaticDirectoryGetFiles_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<SyncDirectoryEnumerationAnalyzer>("""
                           using System.IO;
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M()
                               {
                                   {|E128274:Directory.GetFiles(".")|};
                                   await Task.Yield();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AsyncMethod_EnumerateFilesInForeach_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<SyncDirectoryEnumerationAnalyzer>("""
                           using System.IO;
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M(DirectoryInfo directory)
                               {
                                   foreach (var file in {|E128274:directory.EnumerateFiles()|}) { }
                                   await Task.Yield();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AsyncLocalFunction_GetDirectories_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<SyncDirectoryEnumerationAnalyzer>("""
                           using System.IO;
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M(DirectoryInfo directory)
                               {
                                   async Task Inner()
                                   {
                                       {|E128274:directory.GetDirectories()|};
                                       await Task.Yield();
                                   }

                                   await Inner();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SynchronousMethod_GetFiles_NoFire()
    {
        return AnalyzerTestRunner.VerifyAsync<SyncDirectoryEnumerationAnalyzer>("""
                           using System.IO;

                           class C
                           {
                               void M(DirectoryInfo directory)
                               {
                                   directory.GetFiles();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AsyncMethod_SyncLambdaInsideTaskRun_NoFire()
    {
        return AnalyzerTestRunner.VerifyAsync<SyncDirectoryEnumerationAnalyzer>("""
                           using System.IO;
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M(DirectoryInfo directory)
                               {
                                   await Task.Run(() => directory.GetFiles());
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AsyncMethod_ExistsProperty_NoFire()
    {
        return AnalyzerTestRunner.VerifyAsync<SyncDirectoryEnumerationAnalyzer>("""
                           using System.IO;
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M(DirectoryInfo directory)
                               {
                                   _ = directory.Exists;
                                   await Task.Yield();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AsyncMethod_FileExists_NoFire()
    {
        return AnalyzerTestRunner.VerifyAsync<SyncDirectoryEnumerationAnalyzer>("""
                           using System.IO;
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M()
                               {
                                   _ = File.Exists("file.txt");
                                   await Task.Yield();
                               }
                           }
                           """);
    }
}
