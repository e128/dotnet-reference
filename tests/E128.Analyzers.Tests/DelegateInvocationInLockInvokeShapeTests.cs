using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class DelegateInvocationInLockInvokeShapeTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenANonDelegateInvokeMethodRunsInsideALock()
    {
        return AnalyzerTestRunner.VerifyAsync<DelegateInvocationInLockAnalyzer>("""
            sealed class Runner
            {
                public void Invoke() { }
            }

            class C
            {
                private readonly object _gate = new();
                private readonly Runner _runner = new();

                Runner Current => _runner;

                void M(Runner parameter)
                {
                    var local = new Runner();
                    lock (_gate)
                    {
                        local.Invoke();
                        parameter.Invoke();
                        _runner.Invoke();
                        Current.Invoke();
                        new Runner().Invoke();
                        parameter.ToString();
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAnInvokeExtensionRunsOnADelegateInsideALock()
    {
        return AnalyzerTestRunner.VerifyAsync<DelegateInvocationInLockAnalyzer>("""
            using System;

            static class Extensions
            {
                public static void Invoke(this Action action, int times) { }
            }

            class C
            {
                private readonly object _gate = new();
                private Action _field = static () => { };

                Action Property => _field;

                event Action Changed;

                void M(Action parameter)
                {
                    Action local = static () => { };
                    lock (_gate)
                    {
                        {|E128332:parameter.Invoke(1)|};
                        {|E128332:local.Invoke(1)|};
                        {|E128332:_field.Invoke(1)|};
                        {|E128332:Property.Invoke(1)|};
                        {|E128332:Changed.Invoke(1)|};
                    }
                }
            }
            """);
    }
}
