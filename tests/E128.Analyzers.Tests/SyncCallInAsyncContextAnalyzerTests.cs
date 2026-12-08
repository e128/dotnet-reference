using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class SyncCallInAsyncContextAnalyzerTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<SyncCallInAsyncContextAnalyzer>(
            code,
            options: VsThreading101To110Stubs.Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenSyncMethodHasAsyncSiblingInAsyncMethod()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           class C
                           {
                               void Read() { }

                               Task ReadAsync() { return Task.CompletedTask; }

                               async Task M()
                               {
                                   {|E128312:Read()|};
                                   await Task.Yield();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenSyncMethodHasAsyncSiblingInTaskReturningMethod()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           class C
                           {
                               void Read() { }

                               Task ReadAsync() { return Task.CompletedTask; }

                               Task M()
                               {
                                   {|E128312:Read()|};
                                   return Task.CompletedTask;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenSyncMethodHasAsyncSiblingInValueTaskReturningMethod()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           class C
                           {
                               void Read() { }

                               ValueTask ReadAsync() { return default; }

                               ValueTask M()
                               {
                                   {|E128312:Read()|};
                                   return default;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenValueReturningMethodHasMatchingAsyncSibling()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           class C
                           {
                               int Count() { return 1; }

                               Task<int> CountAsync() { return Task.FromResult(1); }

                               async Task M()
                               {
                                   var n = {|E128312:Count()|};
                                   await Task.Yield();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenSiblingLivesOnReceiverBaseType()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           class Base
                           {
                               public void Flush() { }

                               public Task FlushAsync() { return Task.CompletedTask; }
                           }

                           class Derived : Base
                           {
                           }

                           class C
                           {
                               async Task M(Derived value)
                               {
                                   {|E128312:value.Flush()|};
                                   await Task.Yield();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenSiblingAcceptsOptionalCancellationToken()
    {
        return VerifyAsync("""
                           using System.Threading;
                           using System.Threading.Tasks;

                           class C
                           {
                               void Save(string name) { }

                               Task SaveAsync(string name, CancellationToken token = default) { return Task.CompletedTask; }

                               async Task M()
                               {
                                   {|E128312:Save("a")|};
                                   await Task.Yield();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenGenericMethodHasGenericAsyncSibling()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           class C
                           {
                               void Load<T>(T value) { }

                               Task LoadAsync<T>(T value) { return Task.CompletedTask; }

                               async Task M()
                               {
                                   {|E128312:Load<int>(1)|};
                                   await Task.Yield();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenStaticSyncMethodHasStaticAsyncSibling()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           static class Helper
                           {
                               public static void Run() { }

                               public static Task RunAsync() { return Task.CompletedTask; }
                           }

                           class C
                           {
                               async Task M()
                               {
                                   {|E128312:Helper.Run()|};
                                   await Task.Yield();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenSyncExtensionMethodHasSiblingInSameStaticClass()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           static class Extensions
                           {
                               public static void Touch(this string value) { }

                               public static Task TouchAsync(this string value) { return Task.CompletedTask; }
                           }

                           class C
                           {
                               async Task M(string text)
                               {
                                   {|E128312:text.Touch()|};
                                   await Task.Yield();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenFrameworkFileCallRunsInAsyncMethod()
    {
        return VerifyAsync("""
                           using System.IO;
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M(string path)
                               {
                                   var text = {|E128312:File.ReadAllText(path)|};
                                   await Task.Yield();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenSyncLambdaReturnsTask()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading.Tasks;

                           class C
                           {
                               void Read() { }

                               Task ReadAsync() { return Task.CompletedTask; }

                               void M()
                               {
                                   Func<Task> work = () =>
                                   {
                                       {|E128312:Read()|};
                                       return Task.CompletedTask;
                                   };
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTaskWaitRunsInAsyncMethod()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M(Task t)
                               {
                                   {|E128312:t.Wait()|};
                                   await Task.Yield();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTaskWaitRunsInTaskReturningMethod()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           class C
                           {
                               Task M(Task t)
                               {
                                   {|E128312:t.Wait()|};
                                   return Task.CompletedTask;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTaskWaitAllOrWaitAnyRunsInAsyncMethod()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M(Task first, Task second)
                               {
                                   {|E128312:Task.WaitAll(first, second)|};
                                   var index = {|E128312:Task.WaitAny(first, second)|};
                                   await Task.Yield();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenWaitOnGenericTaskRunsInAsyncMethod()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M(Task<int> t)
                               {
                                   {|E128312:t.Wait()|};
                                   await Task.Yield();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenJoinableTaskFactoryRunInTaskReturningMethod()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;
                           using Microsoft.VisualStudio.Threading;

                           class C
                           {
                               JoinableTaskFactory jtf;

                               Task M()
                               {
                                   {|E128312:jtf.Run(() => TplExtensions.CompletedTask)|};
                                   return Task.CompletedTask;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenJoinableTaskFactoryRunOfTInAsyncMethod()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;
                           using Microsoft.VisualStudio.Threading;

                           class C
                           {
                               JoinableTaskFactory jtf;

                               async Task M()
                               {
                                   var value = {|E128312:jtf.Run(() => Task.FromResult(1))|};
                                   await Task.Yield();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenJoinableTaskJoinInAsyncMethod()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;
                           using Microsoft.VisualStudio.Threading;

                           class C
                           {
                               async Task M(JoinableTask joinableTask, JoinableTask<int> typedTask)
                               {
                                   {|E128312:joinableTask.Join()|};
                                   var value = {|E128312:typedTask.Join()|};
                                   await Task.Yield();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenContainingMethodIsSynchronous()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           class C
                           {
                               void Read() { }

                               Task ReadAsync() { return Task.CompletedTask; }

                               void M(Task t)
                               {
                                   Read();
                                   t.Wait();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenFrameworkFileCallRunsInNonAsyncTaskReturningMethod()
    {
        return VerifyAsync("""
                           using System.IO;
                           using System.Threading.Tasks;

                           class C
                           {
                               Task M(string path)
                               {
                                   var text = File.ReadAllText(path);
                                   return Task.CompletedTask;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenNoAsyncSiblingExists()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           class C
                           {
                               void Read() { }

                               async Task M()
                               {
                                   Read();
                                   await Task.Yield();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenSiblingReturnsVoid()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           class C
                           {
                               void Read() { }

                               void ReadAsync() { }

                               async Task M()
                               {
                                   Read();
                                   await Task.Yield();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenSiblingIsObsolete()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading.Tasks;

                           class C
                           {
                               void Read() { }

                               [Obsolete]
                               Task ReadAsync() { return Task.CompletedTask; }

                               async Task M()
                               {
                                   Read();
                                   await Task.Yield();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenSiblingNeedsAnExtraRequiredArgument()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           class C
                           {
                               void Read() { }

                               Task ReadAsync(int count) { return Task.CompletedTask; }

                               async Task M()
                               {
                                   Read();
                                   await Task.Yield();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenSiblingReturnTypeDoesNotMatchSyncResult()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           class C
                           {
                               int Count() { return 1; }

                               Task<string> CountAsync() { return Task.FromResult(string.Empty); }

                               async Task M()
                               {
                                   var n = Count();
                                   await Task.Yield();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenSiblingIsInaccessibleOnOtherType()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           class Other
                           {
                               public void Flush() { }

                               private Task FlushAsync() { return Task.CompletedTask; }
                           }

                           class C
                           {
                               async Task M(Other other)
                               {
                                   other.Flush();
                                   await Task.Yield();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenSyncMethodAlreadyReturnsTask()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           class C
                           {
                               Task Read() { return Task.CompletedTask; }

                               Task ReadAsync() { return Task.CompletedTask; }

                               async Task M()
                               {
                                   await Read();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCallSitsInSynchronousLocalFunctionOfAsyncMethod()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           class C
                           {
                               void Read() { }

                               Task ReadAsync() { return Task.CompletedTask; }

                               async Task M()
                               {
                                   Inner();
                                   await Task.Yield();

                                   void Inner()
                                   {
                                       Read();
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCallSitsInSynchronousAnonymousMethodOfAsyncMethod()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading.Tasks;

                           class C
                           {
                               void Read() { }

                               Task ReadAsync() { return Task.CompletedTask; }

                               async Task M()
                               {
                                   Action work = delegate { Read(); };
                                   work();
                                   await Task.Yield();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCallIsTheAsyncSiblingItself()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           class C
                           {
                               Task ReadAsync() { return Task.CompletedTask; }

                               async Task M()
                               {
                                   await ReadAsync();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenMemoryStreamIsTheStaticReceiver()
    {
        return VerifyAsync("""
                           using System.IO;
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M(MemoryStream memory, UnmanagedMemoryStream unmanaged, byte[] buffer)
                               {
                                   memory.Write(buffer, 0, 1);
                                   memory.Flush();
                                   memory.Read(buffer, 0, 1);
                                   memory.CopyTo(Stream.Null);
                                   unmanaged.Read(buffer, 0, 1);
                                   await Task.Yield();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenMemoryStreamOperationRunsThroughStreamReceiver()
    {
        return VerifyAsync("""
                           using System.IO;
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M(Stream stream, byte[] buffer)
                               {
                                   {|E128312:stream.Write(buffer, 0, 1)|};
                                   await Task.Yield();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenMethodIsListedInSyncMethodsExclusionFile()
    {
        return AnalyzerTestRunner.VerifyAsync<SyncCallInAsyncContextAnalyzer>(
            """
            using System.Threading.Tasks;

            namespace Demo
            {
                class Gate
                {
                    public void Enter() { }

                    public Task EnterAsync() { return Task.CompletedTask; }
                }

                class C
                {
                    async Task M(Gate gate)
                    {
                        gate.Enter();
                        await Task.Yield();
                    }
                }
            }
            """,
            options: new AnalyzerTestOptions
            {
                AdditionalFiles =
                [
                    ("vs-threading.SyncMethodsToExcludeFromVSTHRD103.txt", "# excluded\n[Demo.Gate]::Enter\n")
                ]
            });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenExclusionFileNamesAnotherMethod()
    {
        return AnalyzerTestRunner.VerifyAsync<SyncCallInAsyncContextAnalyzer>(
            """
            using System.Threading.Tasks;

            namespace Demo
            {
                class Gate
                {
                    public void Enter() { }

                    public Task EnterAsync() { return Task.CompletedTask; }
                }

                class C
                {
                    async Task M(Gate gate)
                    {
                        {|E128312:gate.Enter()|};
                        await Task.Yield();
                    }
                }
            }
            """,
            options: new AnalyzerTestOptions
            {
                AdditionalFiles =
                [
                    ("vs-threading.SyncMethodsToExcludeFromVSTHRD103.txt", "[Demo.Gate]::Exit\n")
                ]
            });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCallIsNotAnInvocation()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           class C
                           {
                               int Count => 1;

                               Task<int> CountAsync() { return Task.FromResult(1); }

                               async Task M()
                               {
                                   var n = Count;
                                   await Task.Yield();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCallCannotBind()
    {
        return AnalyzerTestRunner.VerifyAsync<SyncCallInAsyncContextAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M()
                               {
                                   {|CS0103:Missing|}();
                                   await Task.Yield();
                               }
                           }
                           """);
    }
}
