namespace E128.Analyzers.Tests;

internal static class AuthorizationTestRuntime
{
    internal const string StubSource =
        """
        namespace Microsoft.AspNetCore.Authorization
        {
            public interface IAuthorizationService
            {
                System.Threading.Tasks.Task<AuthorizationResult> AuthorizeAsync(
                    object user,
                    object resource,
                    string policyName);
            }

            public sealed class AuthorizationResult
            {
                public bool Succeeded { get; set; }
            }
        }
        """;
}
