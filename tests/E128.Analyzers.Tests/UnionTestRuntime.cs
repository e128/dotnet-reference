namespace E128.Analyzers.Tests;

/// <summary>
///     Compiler-required runtime surface for the C# union feature. The net10.0 reference
///     assemblies predate the union runtime, so the tests inject this source and the
///     compiler binds the synthesized interface and attribute to it.
/// </summary>
internal static class UnionTestRuntime
{
    internal const string StubSource =
        """
        namespace System.Runtime.CompilerServices
        {
            /// <summary>Marks a type as a union.</summary>
            [global::System.AttributeUsage(
                global::System.AttributeTargets.Struct | global::System.AttributeTargets.Class,
                AllowMultiple = false)]
            public sealed class UnionAttribute : global::System.Attribute
            {
                /// <summary>Creates the attribute.</summary>
                public UnionAttribute()
                {
                }
            }

            /// <summary>Marks a type as a closed type.</summary>
            [global::System.AttributeUsage(
                global::System.AttributeTargets.Struct | global::System.AttributeTargets.Class,
                AllowMultiple = false)]
            public sealed class IsClosedTypeAttribute : global::System.Attribute
            {
                /// <summary>Creates the attribute.</summary>
                public IsClosedTypeAttribute()
                {
                }
            }

            /// <summary>The union runtime interface.</summary>
            public interface IUnion
            {
            }
        }
        """;
}
