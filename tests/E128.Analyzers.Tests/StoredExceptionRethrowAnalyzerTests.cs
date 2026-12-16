using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class StoredExceptionRethrowAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenWorkerThreadExceptionIsThrownAfterJoin()
    {
        return AnalyzerTestRunner.VerifyAsync<StoredExceptionRethrowAnalyzer>("""
            using System;
            using System.Threading;

            class C
            {
                void Work() { }

                void M()
                {
                    Exception saved = null;
                    var t = new Thread(() =>
                    {
                        try { Work(); }
                        catch (Exception e) { saved = e; }
                    });
                    t.Start();
                    t.Join();
                    if (saved != null)
                    {
                        {|E128394:throw saved;|}
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenStoredFieldIsThrownInAnotherMethod()
    {
        return AnalyzerTestRunner.VerifyAsync<StoredExceptionRethrowAnalyzer>("""
            using System;

            class C
            {
                private Exception _failure;

                void Run()
                {
                    try { }
                    catch (Exception ex) { this._failure = ex; }
                }

                void Rethrow()
                {
                    {|E128394:throw _failure;|}
                }

                void RethrowThroughThis()
                {
                    {|E128394:throw this._failure;|}
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenThrowUsesCastParenthesesOrNullForgiving()
    {
        return AnalyzerTestRunner.VerifyAsync<StoredExceptionRethrowAnalyzer>("""
            using System;

            class C
            {
                void M()
                {
                    Exception saved = null;
                    try { }
                    catch (Exception ex) { saved = (Exception)ex; }
                    if (saved is not null)
                    {
                        {|E128394:throw (saved);|}
                    }

                    Exception other = null;
                    try { }
                    catch (InvalidOperationException ex) { other ??= (ex); }
                    {|E128394:throw other!;|}
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenThrowExpressionUsesStoredException()
    {
        return AnalyzerTestRunner.VerifyAsync<StoredExceptionRethrowAnalyzer>("""
            using System;

            class C
            {
                Exception _failure;

                void Run()
                {
                    try { }
                    catch (Exception ex) { _failure = ex; }
                }

                int Value(int? input) => input ?? {|E128394:throw _failure|};
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenThrowIsInDifferentCatchClause()
    {
        return AnalyzerTestRunner.VerifyAsync<StoredExceptionRethrowAnalyzer>("""
            using System;

            class C
            {
                void M()
                {
                    Exception saved = null;
                    try { }
                    catch (InvalidOperationException ex) { saved = ex; }
                    try { }
                    catch (ArgumentException)
                    {
                        {|E128394:throw saved;|}
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenStoredExceptionCrossesPartialDeclarations()
    {
        return AnalyzerTestRunner.VerifyAsync<StoredExceptionRethrowAnalyzer>("""
            using System;

            partial class C
            {
                void Run()
                {
                    try { }
                    catch (Exception ex) { _failure = ex; }
                }
            }

            partial class C
            {
                private Exception _failure;

                void Rethrow()
                {
                    {|E128394:throw _failure;|}
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenExceptionDispatchInfoRethrows()
    {
        return AnalyzerTestRunner.VerifyAsync<StoredExceptionRethrowAnalyzer>("""
            using System;
            using System.Runtime.ExceptionServices;

            class C
            {
                void M()
                {
                    Exception saved = null;
                    try { }
                    catch (Exception e) { saved = e; }
                    if (saved != null)
                    {
                        ExceptionDispatchInfo.Capture(saved).Throw();
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenNewExceptionWrapsStoredException()
    {
        return AnalyzerTestRunner.VerifyAsync<StoredExceptionRethrowAnalyzer>("""
            using System;

            class C
            {
                void M()
                {
                    Exception saved = null;
                    try { }
                    catch (Exception e) { saved = e; }
                    if (saved != null)
                    {
                        throw new InvalidOperationException("failed", saved);
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenBareRethrowOrCatchVariableThrow()
    {
        return AnalyzerTestRunner.VerifyAsync<StoredExceptionRethrowAnalyzer>("""
            using System;

            class C
            {
                void M()
                {
                    try { }
                    catch { throw; }

                    try { }
                    catch (Exception ex) { throw ex; }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenThrowStaysInsideStoringClause()
    {
        return AnalyzerTestRunner.VerifyAsync<StoredExceptionRethrowAnalyzer>("""
            using System;

            class C
            {
                void M()
                {
                    Exception saved = null;
                    try { }
                    catch (Exception ex)
                    {
                        saved = ex;
                        throw saved;
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenStoredLocalIsOverwrittenBeforeThrow()
    {
        return AnalyzerTestRunner.VerifyAsync<StoredExceptionRethrowAnalyzer>("""
            using System;

            class C
            {
                void M()
                {
                    Exception saved = null;
                    try { }
                    catch (Exception e) { saved = e; }
                    saved = new InvalidOperationException();
                    throw saved;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenNoCatchClauseStoredTheValue()
    {
        return AnalyzerTestRunner.VerifyAsync<StoredExceptionRethrowAnalyzer>("""
            using System;

            class C
            {
                private readonly Exception _factory = new InvalidOperationException();

                void M(Exception parameter)
                {
                    var created = new InvalidOperationException();
                    throw created;
                }

                void N(Exception parameter) { throw parameter; }

                void O() { throw _factory; }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAssignmentIsOutsideAnyCatchClause()
    {
        return AnalyzerTestRunner.VerifyAsync<StoredExceptionRethrowAnalyzer>("""
            using System;

            class C
            {
                void M(Exception input)
                {
                    Exception saved = null;
                    try { }
                    catch (Exception ex) { Log(ex); }
                    saved = input;
                    throw saved;
                }

                void Log(Exception ex) { }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenStoredValuePassesThroughMember()
    {
        return AnalyzerTestRunner.VerifyAsync<StoredExceptionRethrowAnalyzer>("""
            using System;
            using System.Collections.Generic;

            class C
            {
                private readonly List<Exception> _failures = new();
                public Exception Failure { get; private set; }

                void Run()
                {
                    try { }
                    catch (Exception ex)
                    {
                        _failures.Add(ex);
                        Failure = ex;
                    }
                }

                void Rethrow()
                {
                    throw _failures[0];
                }

                void RethrowProperty()
                {
                    throw Failure;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCodeIsGenerated()
    {
        return AnalyzerTestRunner.VerifyAsync<StoredExceptionRethrowAnalyzer>("""
            // <auto-generated/>
            using System;

            class C
            {
                void M()
                {
                    Exception saved = null;
                    try { }
                    catch (Exception e) { saved = e; }
                    throw saved;
                }
            }
            """);
    }
}
