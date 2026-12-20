using System;
using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class MixedOwnershipMemberBranchCoverageTests
{
    private const string OtherInstanceSource = """
                                               class C
                                               {
                                                   private System.IO.Stream _stream = new System.IO.MemoryStream();

                                                   public C(System.IO.Stream stream, C other)
                                                   {
                                                       other._stream = stream;
                                                   }
                                               }
                                               """;

    private const string StaticMemberSource = """
                                              class C
                                              {
                                                  private static System.IO.Stream s_shared = new System.IO.MemoryStream();

                                                  public C(System.IO.Stream stream)
                                                  {
                                                      s_shared = stream;
                                                  }
                                              }
                                              """;

    private const string VisibleFieldsSource = """
                                               class C
                                               {
                                                   protected System.IDisposable {|E128354:Protected|} = new System.IO.MemoryStream();
                                                   internal System.IDisposable {|E128354:Internal|} = new System.IO.MemoryStream();
                                                   protected internal System.IDisposable {|E128354:ProtectedInternal|} = new System.IO.MemoryStream();
                                                   private protected System.IDisposable PrivateProtected = new System.IO.MemoryStream();
                                               }
                                               """;

    private const string ConstantConditionSource = """
                                                   class C
                                                   {
                                                       private readonly System.IO.Stream _injected;
                                                       private readonly System.IO.Stream _created;

                                                       public C(System.IO.Stream stream)
                                                       {
                                                           _injected = true ? stream : new System.IO.MemoryStream();
                                                           _created = false ? stream : new System.IO.MemoryStream();
                                                       }
                                                   }
                                                   """;

    private const string UserConversionSource = """
                                                sealed class Maker
                                                {
                                                    public static implicit operator System.IO.Stream(Maker maker) => throw null;
                                                }

                                                class C
                                                {
                                                    private readonly System.IO.Stream _stream;

                                                    public C(System.IO.Stream stream, bool flag)
                                                    {
                                                        _stream = flag ? stream : new Maker();
                                                    }
                                                }
                                                """;

    private const string NonFactoryCallSource = """
                                                class C
                                                {
                                                    private readonly System.IDisposable _made;
                                                    private readonly System.IDisposable _handle;

                                                    public C(System.IDisposable resource, bool flag)
                                                    {
                                                        _made = flag ? resource : Make();
                                                        _handle = flag ? resource : System.IO.File.OpenHandle("x");
                                                    }

                                                    private static System.IDisposable Make() => throw null;
                                                }
                                                """;

    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<MixedOwnershipMemberAnalyzer>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenConstructorAssignsMemberOfAnotherInstance()
    {
        return VerifyAsync(OtherInstanceSource);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenConstructorAssignsStaticMember()
    {
        return VerifyAsync(StaticMemberSource);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenPropertyIsNotAnAutoProperty()
    {
        return VerifyAsync("""
                           class C
                           {
                               public System.IO.Stream Stream { get => throw null; set { } }

                               public C(System.IO.Stream stream, bool flag)
                               {
                                   Stream = flag ? stream : new System.IO.MemoryStream();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenPublicPropertyHasPrivateSetter()
    {
        return VerifyAsync("""
                           class C
                           {
                               public System.IO.Stream Stream { get; private set; } = new System.IO.MemoryStream();
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenFieldIsProtectedOrInternalAndHoldsCreatedValue()
    {
        return VerifyAsync(VisibleFieldsSource);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenCoalesceMixesInjectedAndCreatedValue()
    {
        return VerifyAsync("""
                           class C
                           {
                               private readonly System.IO.Stream {|E128354:_stream|};

                               public C(System.IO.Stream stream)
                               {
                                   _stream = stream ?? new System.IO.MemoryStream();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenConstantConditionSelectsOneBranch()
    {
        return VerifyAsync(ConstantConditionSource);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenUserDefinedConversionProducesTheValue()
    {
        return VerifyAsync(UserConversionSource);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenInvocationIsNotAFileFactory()
    {
        return VerifyAsync(NonFactoryCallSource);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenStructMixesInjectedAndCreatedValue()
    {
        return VerifyAsync("""
                           struct S
                           {
                               private System.IO.Stream {|E128354:_stream|};

                               public S(System.IO.Stream stream, bool flag)
                               {
                                   _stream = flag ? stream : new System.IO.MemoryStream();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenGetterOnlyAutoPropertyMixesInConstructor()
    {
        return VerifyAsync("""
                           class C
                           {
                               public System.IO.Stream {|E128354:Stream|} { get; }

                               public C(System.IO.Stream stream, bool flag)
                               {
                                   Stream = flag ? stream : new System.IO.MemoryStream();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Initialize_RejectsNullContext()
    {
        _ = Assert.Throws<ArgumentNullException>(static () => new MixedOwnershipMemberAnalyzer().Initialize(null!));
    }
}
