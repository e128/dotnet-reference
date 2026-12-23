using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using E128.Reference.Core.Models;

namespace E128.Reference.Core.Repositories;

/// <summary>
///     Persistence abstraction for greetings. A repository keeps the newest <c lang="csharp">capacity</c> greetings
///     and returns them newest first.
/// </summary>
public interface IGreetingRepository
{
    /// <summary>
    ///     Stores a greeting. When the repository holds <c lang="csharp">capacity</c> greetings, the oldest one is dropped.
    /// </summary>
    /// <param name="greeting">The greeting to store.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that completes when the greeting is stored.</returns>
    ValueTask SaveAsync(Greeting greeting, CancellationToken cancellationToken);

    /// <summary>
    ///     Returns the newest stored greetings, newest first.
    /// </summary>
    /// <param name="count">The number of greetings to return. The value clamps to the range 0 to the number stored.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The newest greetings, newest first.</returns>
    ValueTask<IReadOnlyList<Greeting>> GetRecentAsync(int count, CancellationToken cancellationToken);
}
