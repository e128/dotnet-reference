using System.Net.Http;
using System.Threading.Tasks;

namespace Corpus;

internal static class AsyncWork
{
    internal static int BlockAsync(Task<int> task)
    {
        return task.Result;
    }

    internal static async void FireAndForget()
    {
        await Task.Delay(1);
    }

    internal static HttpClient CreateClient()
    {
        return new HttpClient();
    }
}
