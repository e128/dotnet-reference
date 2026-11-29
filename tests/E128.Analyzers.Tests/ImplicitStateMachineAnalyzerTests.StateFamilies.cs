using System.Threading.Tasks;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed partial class ImplicitStateMachineAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task TwoFlagsCoWritten_SingleSetupBody_Silent()
    {
        return VerifyAsync("""
                           sealed class Pair
                           {
                               private bool _a;
                               private bool _b;

                               public void Setup(bool a, bool b)
                               {
                                   _a = a;
                                   _b = b;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task TwoFlagsCoWritten_TwoUnknownBodies_Silent()
    {
        return VerifyAsync("""
                           sealed class Pair
                           {
                               private bool _a;
                               private bool _b;

                               public void First(bool value)
                               {
                                   _a = value;
                                   _b = !value;
                               }

                               public void Second(bool value)
                               {
                                   _a = !value;
                                   _b = value;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task TwoFlagsCoWritten_ContrastingBody_Fires()
    {
        return VerifyAsync("""
                           sealed class {|E128218:Classifier|}
                           {
                               public bool IsClassifying { get; set; }

                               private bool _cancelRequested;

                               public void Run()
                               {
                                   IsClassifying = true;
                                   _cancelRequested = false;
                               }

                               public void Cancel()
                               {
                                   _cancelRequested = true;
                               }

                               public void Finish()
                               {
                                   IsClassifying = false;
                                   _cancelRequested = false;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task TwoFlagsCoWritten_ResetInSameBody_Fires()
    {
        return VerifyAsync("""
                           sealed class {|E128218:Classifier|}
                           {
                               public bool IsClassifying { get; set; }

                               private bool _cancelRequested;

                               public void Run()
                               {
                                   IsClassifying = true;
                                   _cancelRequested = false;

                                   try
                                   {
                                       _ = IsClassifying;
                                   }
                                   finally
                                   {
                                       IsClassifying = false;
                                   }
                               }

                               public void Cancel()
                               {
                                   _cancelRequested = true;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task TwoFlagsCoRead_Silent()
    {
        return VerifyAsync("""
                           sealed class Machine
                           {
                               private bool _a;
                               private bool _b;

                               public void SetA(bool value) { _a = value; }
                               public void SetB(bool value) { _b = value; }

                               public void Run()
                               {
                                   if (_a && !_b)
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ForLifecyclePairWrittenApart()
    {
        return VerifyAsync("""
                           sealed class {|E128218:Machine|}
                           {
                               private bool _watching;
                               private bool _disposed;

                               public void Arm()
                               {
                                   if (_watching)
                                   {
                                       return;
                                   }

                                   _watching = true;
                               }

                               public void Dispose()
                               {
                                   if (_disposed)
                                   {
                                       return;
                                   }

                                   _disposed = true;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenLifecyclePairSharesOneBody()
    {
        return VerifyAsync("""
                           sealed class Machine
                           {
                               private bool _watching;
                               private bool _disposed;

                               public void Run()
                               {
                                   if (_watching || _disposed)
                                   {
                                       return;
                                   }

                                   _watching = true;
                                   _disposed = true;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenLifecyclePairNamesLackVocabulary()
    {
        return VerifyAsync("""
                           sealed class Machine
                           {
                               private bool _cacheWarmed;
                               private bool _headerParsed;

                               public void Warm()
                               {
                                   if (_cacheWarmed)
                                   {
                                       return;
                                   }

                                   _cacheWarmed = true;
                               }

                               public void Parse()
                               {
                                   if (_headerParsed)
                                   {
                                       return;
                                   }

                                   _headerParsed = true;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForLifecyclePairInARecord()
    {
        return VerifyAsync("""
                           sealed record Machine
                           {
                               private bool _watching;
                               private bool _disposed;

                               public void Arm()
                               {
                                   if (_watching)
                                   {
                                       return;
                                   }

                                   _watching = true;
                               }

                               public void Dispose()
                               {
                                   if (_disposed)
                                   {
                                       return;
                                   }

                                   _disposed = true;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenLifecycleFlagsAreNotRead()
    {
        return VerifyAsync("""
                           sealed class Machine
                           {
                               private bool _watching;
                               private bool _disposed;

                               public void Arm() { _watching = true; }
                               public void Dispose() { _disposed = true; }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenOneLifecycleFlagTakesBothValues()
    {
        return VerifyAsync("""
                           sealed class Machine
                           {
                               private bool _started;
                               private bool _disposed;

                               public void Start()
                               {
                                   if (_started)
                                   {
                                       return;
                                   }

                                   _started = true;
                               }

                               public void Stop()
                               {
                                   _started = false;
                               }

                               public void Dispose()
                               {
                                   if (_disposed)
                                   {
                                       return;
                                   }

                                   _disposed = true;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ForNullableUnionInNestedTernary()
    {
        return VerifyAsync("""
                           sealed record {|E128218:Finding|}(string Cluster, ClashVerdict? Verdict)
                           {
                               internal string Status => Verdict is null
                                   ? "unjudged"
                                   : Verdict.IsConflict ? "conflict" : "agree";
                           }

                           sealed class ClashVerdict
                           {
                               public bool IsConflict { get; set; }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ForNullableUnionInElseIfChain()
    {
        return VerifyAsync("""
                           sealed record {|E128218:Finding|}(string Cluster, ClashVerdict? Verdict)
                           {
                               internal string Status()
                               {
                                   if (Verdict is null)
                                   {
                                       return "unjudged";
                                   }
                                   else if (Verdict.IsConflict)
                                   {
                                       return "conflict";
                                   }
                                   else
                                   {
                                       return "agree";
                                   }
                               }
                           }

                           sealed class ClashVerdict
                           {
                               public bool IsConflict { get; set; }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForNullableQueryWithoutNestedBranch()
    {
        return VerifyAsync("""
                           sealed class Customer
                           {
                               public bool IsActive { get; set; }
                           }

                           sealed class Order
                           {
                               public Customer? Customer { get; set; }

                               public bool HasActiveCustomer => Customer is not null && Customer.IsActive;

                               public bool HasActive => Customer is not null ? Customer.IsActive : false;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForNullableNullCheckWithoutBoolRead()
    {
        return VerifyAsync("""
                           sealed class Customer
                           {
                               public bool IsActive { get; set; }
                           }

                           sealed class Order
                           {
                               public Customer? Customer { get; set; }

                               public string Label => Customer is null ? "none" : "some";
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ForNullableMemberPlusLifecycleBool()
    {
        return VerifyAsync("""
                           using System.Threading;

                           sealed class {|E128218:Adapter|}
                           {
                               private Watch? _watch;
                               private bool _disposed;

                               public void Start(Watch watch)
                               {
                                   if (_disposed)
                                   {
                                       return;
                                   }

                                   _ = Interlocked.Exchange(ref _watch, watch);
                               }

                               public void Stop()
                               {
                                   _ = Interlocked.Exchange(ref _watch, null);
                               }

                               public void Dispose()
                               {
                                   if (_disposed)
                                   {
                                       return;
                                   }

                                   _disposed = true;
                                   Stop();
                               }

                               public void OnChange(Watch watch)
                               {
                                   if (_disposed || ReferenceEquals(Volatile.Read(ref _watch), watch))
                                   {
                                       return;
                                   }
                               }
                           }

                           sealed class Watch
                           {
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenNullableMemberNeverReturnsToNull()
    {
        return VerifyAsync("""
                           using System.Threading;

                           sealed class Adapter
                           {
                               private Watch? _watch;
                               private bool _disposed;

                               public void Start(Watch watch)
                               {
                                   _ = Interlocked.Exchange(ref _watch, watch);
                               }

                               public void Dispose()
                               {
                                   if (_disposed)
                                   {
                                       return;
                                   }

                                   _disposed = true;
                               }

                               public void OnChange(Watch watch)
                               {
                                   if (_disposed || ReferenceEquals(Volatile.Read(ref _watch), watch))
                                   {
                                       return;
                                   }
                               }
                           }

                           sealed class Watch
                           {
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenNullableAndBoolAreReadInSeparateConditions()
    {
        return VerifyAsync("""
                           using System.Threading;

                           sealed class Adapter
                           {
                               private Watch? _watch;
                               private bool _disposed;

                               public void Start(Watch watch)
                               {
                                   _ = Interlocked.Exchange(ref _watch, watch);
                               }

                               public void Stop()
                               {
                                   _ = Interlocked.Exchange(ref _watch, null);
                               }

                               public void Dispose()
                               {
                                   if (_disposed)
                                   {
                                       return;
                                   }

                                   _disposed = true;
                               }

                               public void OnChange(Watch watch)
                               {
                                   if (_disposed)
                                   {
                                       return;
                                   }

                                   if (_watch is null)
                                   {
                                       return;
                                   }

                                   _ = watch;
                               }
                           }

                           sealed class Watch
                           {
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenNullablePairLacksLifecycleVocabulary()
    {
        return VerifyAsync("""
                           using System.Threading;

                           sealed class Adapter
                           {
                               private Endpoint? _endpoint;
                               private bool _flag;

                               public void Set(Endpoint endpoint)
                               {
                                   _ = Interlocked.Exchange(ref _endpoint, endpoint);
                               }

                               public void Clear()
                               {
                                   _ = Interlocked.Exchange(ref _endpoint, null);
                               }

                               public void Flip()
                               {
                                   _flag = !_flag;
                               }

                               public void OnChange(Endpoint endpoint)
                               {
                                   if (_flag || ReferenceEquals(_endpoint, endpoint))
                                   {
                                       return;
                                   }
                               }
                           }

                           sealed class Endpoint
                           {
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ForCompareExchangeWrites()
    {
        return VerifyAsync("""
                           using System.Threading;

                           sealed class {|E128218:Machine|}
                           {
                               private bool _a;
                               private bool _b;
                               private bool _c;

                               public void Start()
                               {
                                   _ = Interlocked.CompareExchange(ref _a, true, false);
                                   _ = Interlocked.CompareExchange(ref _b, false, true);
                               }

                               public void Stop()
                               {
                                   _ = Interlocked.CompareExchange(ref _a, false, true);
                                   _ = Interlocked.CompareExchange(ref _b, true, false);
                                   _c = !_c;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ForUnsafeAsRefWrite()
    {
        return VerifyAsync("""
                           using System.Runtime.CompilerServices;

                           sealed class {|E128218:Machine|}
                           {
                               private bool _a;
                               private bool _b;
                               private bool _c;

                               public void Start()
                               {
                                   Unsafe.AsRef(in _a) = true;
                                   _b = false;
                               }

                               public void Stop()
                               {
                                   Unsafe.AsRef(in _a) = false;
                                   _b = true;
                                   _c = !_c;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ForRefLocalAliasWrite()
    {
        return VerifyAsync("""
                           sealed class {|E128218:Machine|}
                           {
                               private bool _a;
                               private bool _b;
                               private bool _c;

                               public void Start()
                               {
                                   ref bool flag = ref _a;
                                   flag = true;
                                   _b = false;
                               }

                               public void Stop()
                               {
                                   ref bool flag = ref _a;
                                   flag = false;
                                   _b = true;
                                   _c = !_c;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ForRefReturnWrite()
    {
        return VerifyAsync("""
                           sealed class {|E128218:Machine|}
                           {
                               private bool _a;
                               private bool _b;
                               private bool _c;

                               public ref bool A() => ref _a;

                               public void Start()
                               {
                                   A() = true;
                                   _b = false;
                               }

                               public void Stop()
                               {
                                   A() = false;
                                   _b = true;
                                   _c = !_c;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForRefReturnThatChoosesBetweenFields()
    {
        return VerifyAsync("""
                           sealed class Machine
                           {
                               private bool _a;
                               private bool _b;
                               private bool _c;

                               public ref bool Flag(bool first)
                               {
                                   if (first)
                                   {
                                       return ref _a;
                                   }

                                   return ref _b;
                               }

                               public void Start()
                               {
                                   Flag(true) = true;
                                   _b = false;
                               }

                               public void Stop()
                               {
                                   _a = false;
                                   _b = true;
                                   _c = !_c;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ForRefLocalAliasRead()
    {
        return VerifyAsync("""
                           sealed class {|E128218:Machine|}
                           {
                               private bool _a;
                               private bool _b;
                               private bool _c;
                               private bool _d;

                               public void SetA(bool value) { _a = value; }
                               public void SetB(bool value) { _b = value; }
                               public void SetC(bool value) { _c = value; }
                               public void SetD(bool value) { _d = value; }

                               public void Run()
                               {
                                   ref bool flag = ref _a;
                                   if (flag && !_b)
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForRefLocalAliasOfAnotherInstance()
    {
        return VerifyAsync("""
                           sealed class Machine
                           {
                               private bool _a;
                               private bool _b;

                               public void Start(Machine other)
                               {
                                   ref bool flag = ref other._a;
                                   flag = true;
                                   _b = false;
                               }

                               public void Stop()
                               {
                                   _a = false;
                                   _b = true;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForRefLocalAliasReassignedToASecondField()
    {
        return VerifyAsync("""
                           sealed class Machine
                           {
                               private bool _a;
                               private bool _b;

                               public void Start(bool pick)
                               {
                                   ref bool flag = ref _a;
                                   if (pick)
                                   {
                                       flag = ref _b;
                                   }

                                   flag = true;
                                   _b = false;
                               }

                               public void Stop()
                               {
                                   _a = false;
                                   _b = true;
                               }
                           }
                           """);
    }
}
