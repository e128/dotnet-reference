using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class InferClosedTypePolymorphismBranchCoverageTests
{
    private const string Stub = """
                                namespace System.Text.Json
                                {
                                    internal sealed class JsonSerializerOptions
                                    {
                                        public bool InferClosedTypePolymorphism { get; set; }

                                        public bool WriteIndented { get; set; }
                                    }

                                    internal static class JsonSerializer
                                    {
                                        public static string Serialize<TValue>(TValue value, JsonSerializerOptions options = null)
                                        {
                                            return string.Empty;
                                        }

                                        public static string SerializeAsync<TValue>(TValue value, params object[] extras)
                                        {
                                            return string.Empty;
                                        }
                                    }
                                }
                                """;

    private const string Pet = """
                               internal closed class Pet
                               {
                                   public string Name { get; set; } = "";
                               }

                               """;

    private static readonly CodeFixTestOptions FixOptions = CodeFixTestRunner.StrictWarnings with
    {
        LanguageVersion = LanguageVersion.Preview,
        SuppressedDiagnosticIds = ["CS0436"],
        Sources = [UnionTestRuntime.StubSource],
    };

    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<InferClosedTypePolymorphismAnalyzer>(
            "using System.Text.Json;\n\n" + Pet + "\n" + code + "\n\n" + Stub,
            null,
            new AnalyzerTestOptions
            {
                LanguageVersion = LanguageVersion.Preview,
                Sources = [UnionTestRuntime.StubSource],
            });
    }

    private static string FixSource(string code)
    {
        return "using System.Text.Json;\n\n" + Pet + "\n" + code + "\n\n" + Stub;
    }

    private static Task VerifyFixAsync(string code, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<InferClosedTypePolymorphismAnalyzer, InferClosedTypePolymorphismCodeFixProvider>(
            FixSource(code),
            FixSource(fixedCode),
            options: FixOptions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AnalyzeInvocation_Reports_WhenOptionsCreationLacksTheProperty()
    {
        return VerifyAsync("""
                           class C
                           {
                               string NoInitializer(Pet pet)
                               {
                                   return {|E128419:JsonSerializer.Serialize(pet, new JsonSerializerOptions())|};
                               }

                               string OtherInitializer(Pet pet)
                               {
                                   return {|E128419:JsonSerializer.Serialize(pet, new JsonSerializerOptions { WriteIndented = true })|};
                               }

                               string ImplicitCreation(Pet pet)
                               {
                                   return {|E128419:JsonSerializer.Serialize(pet, new())|};
                               }

                               string ImplicitCreationWithInitializer(Pet pet)
                               {
                                   return {|E128419:JsonSerializer.Serialize(pet, new() { WriteIndented = true })|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AnalyzeInvocation_Reports_WhenThePropertyIsAssignedFalse()
    {
        return VerifyAsync("""
                           class C
                           {
                               string M(Pet pet)
                               {
                                   return {|E128419:JsonSerializer.Serialize(pet, new JsonSerializerOptions { InferClosedTypePolymorphism = false })|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AnalyzeInvocation_Silent_WhenThePropertyIsAssignedTrue()
    {
        return VerifyAsync("""
                           class C
                           {
                               string Explicit(Pet pet)
                               {
                                   return JsonSerializer.Serialize(pet, new JsonSerializerOptions { InferClosedTypePolymorphism = true });
                               }

                               string Implicit(Pet pet)
                               {
                                   return JsonSerializer.Serialize(pet, new() { WriteIndented = true, InferClosedTypePolymorphism = true });
                               }

                               string AfterNamedValue(Pet pet)
                               {
                                   return JsonSerializer.Serialize(value: pet, new JsonSerializerOptions { InferClosedTypePolymorphism = true });
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AnalyzeInvocation_Reports_WhenOptionsFollowNamedValueWithFalse()
    {
        return VerifyAsync("""
                           class C
                           {
                               string M(Pet pet)
                               {
                                   return {|E128419:JsonSerializer.Serialize(value: pet, new JsonSerializerOptions { InferClosedTypePolymorphism = false })|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AnalyzeInvocation_Reports_WhenArgumentsAreNamedOutOfOrder()
    {
        return VerifyAsync("""
                           class C
                           {
                               string OptionsFirst(Pet pet)
                               {
                                   return {|E128419:JsonSerializer.Serialize(options: new JsonSerializerOptions(), value: pet)|};
                               }

                               string OptionsLast(Pet pet, JsonSerializerOptions options)
                               {
                                   return {|E128419:JsonSerializer.Serialize(pet, options: options)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AnalyzeInvocation_Silent_WhenArgumentsExceedParametersAndNoOptionsParameterExists()
    {
        return VerifyAsync("""
                           class C
                           {
                               string M(Pet pet)
                               {
                                   return JsonSerializer.SerializeAsync(pet, 1, 2);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AnalyzeInvocation_Silent_WhenTheTypeArgumentIsATypeParameter()
    {
        return VerifyAsync("""
                           class C
                           {
                               string M<T>(T value)
                               {
                                   return JsonSerializer.Serialize(value);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AnalyzeInvocation_Silent_WhenTheTypeArgumentIsADelegate()
    {
        return VerifyAsync("""
                           public delegate void Callback();

                           class C
                           {
                               string M(Callback callback)
                               {
                                   return JsonSerializer.Serialize(callback);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Initialize_Silent_WhenTheCompilationHasNoJsonSerializer()
    {
        return AnalyzerTestRunner.VerifyAsync<InferClosedTypePolymorphismAnalyzer>(
            """
            class C
            {
                string M(object value)
                {
                    return System.Text.Json.JsonSerializer.Serialize(value);
                }
            }
            """,
            null,
            new AnalyzerTestOptions
            {
                References = ReferenceAssemblies.NetStandard.NetStandard20,
                CompilerDiagnostics = CompilerDiagnostics.None
            });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task FixAsync_InsertsOptionsArgument_WhenTheCallPassesNone()
    {
        return VerifyFixAsync(
            """
            class C
            {
                string M(Pet pet)
                {
                    return {|E128419:JsonSerializer.Serialize(pet)|};
                }
            }
            """,
            """
            class C
            {
                string M(Pet pet)
                {
                    return JsonSerializer.Serialize(pet, options: new JsonSerializerOptions { InferClosedTypePolymorphism = true });
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task FixAsync_FlipsTheAssignmentToTrue_WhenThePropertyIsFalse()
    {
        return VerifyFixAsync(
            """
            class C
            {
                string M(Pet pet)
                {
                    return {|E128419:JsonSerializer.Serialize(pet, new JsonSerializerOptions { InferClosedTypePolymorphism = false })|};
                }
            }
            """,
            """
            class C
            {
                string M(Pet pet)
                {
                    return JsonSerializer.Serialize(pet, new JsonSerializerOptions { InferClosedTypePolymorphism = true });
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task FixAsync_FlipsTheAssignmentToTrue_WhenOptionsFollowNamedValue()
    {
        return VerifyFixAsync(
            """
            class C
            {
                string M(Pet pet)
                {
                    return {|E128419:JsonSerializer.Serialize(value: pet, new JsonSerializerOptions { InferClosedTypePolymorphism = false })|};
                }
            }
            """,
            """
            class C
            {
                string M(Pet pet)
                {
                    return JsonSerializer.Serialize(value: pet, new JsonSerializerOptions { InferClosedTypePolymorphism = true });
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task FixAsync_OffersNoFix_WhenOptionsFollowNamedValueAndAreTrue()
    {
        return CodeFixTestRunner.NoFixAsync<InferClosedTypePolymorphismAnalyzer, InferClosedTypePolymorphismCodeFixProvider>(
            FixSource("""
                      class C
                      {
                          string M(Pet pet)
                          {
                              return JsonSerializer.Serialize(value: pet, new JsonSerializerOptions { InferClosedTypePolymorphism = true });
                          }
                      }
                      """),
            FixOptions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task FixAsync_AddsTheAssignment_WhenTheExplicitCreationHasNoInitializer()
    {
        return VerifyFixAsync(
            """
            class C
            {
                string M(Pet pet)
                {
                    return {|E128419:JsonSerializer.Serialize(pet, new JsonSerializerOptions())|};
                }
            }
            """,
            """
            class C
            {
                string M(Pet pet)
                {
                    return JsonSerializer.Serialize(pet, new JsonSerializerOptions() { InferClosedTypePolymorphism = true });
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task FixAsync_AddsTheAssignment_WhenTheImplicitCreationHasNoInitializer()
    {
        return VerifyFixAsync(
            """
            class C
            {
                string M(Pet pet)
                {
                    return {|E128419:JsonSerializer.Serialize(pet, new())|};
                }
            }
            """,
            """
            class C
            {
                string M(Pet pet)
                {
                    return JsonSerializer.Serialize(pet, new() { InferClosedTypePolymorphism = true });
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task FixAsync_OffersNoFix_WhenOptionsComeFromAVariable()
    {
        return CodeFixTestRunner.NoFixAsync<InferClosedTypePolymorphismAnalyzer, InferClosedTypePolymorphismCodeFixProvider>(
            FixSource("""
                      class C
                      {
                          string M(Pet pet, JsonSerializerOptions options)
                          {
                              return {|E128419:JsonSerializer.Serialize(pet, options)|};
                          }
                      }
                      """),
            FixOptions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task FixAsync_InsertsOptions_WhenSerializationIsAnArgument()
    {
        return VerifyFixAsync(
            """
            class C
            {
                string M(Pet pet)
                {
                    return string.Concat({|E128419:JsonSerializer.Serialize(pet)|}, "");
                }
            }
            """,
            """
            class C
            {
                string M(Pet pet)
                {
                    return string.Concat(JsonSerializer.Serialize(pet, options: new JsonSerializerOptions { InferClosedTypePolymorphism = true }), "");
                }
            }
            """);
    }
}
