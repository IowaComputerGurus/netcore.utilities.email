using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace ICG.NetCore.Utilities.Email;

/// <summary>
///     Storage for captured email messages
/// </summary>
public interface IEmailOutbox
{
    /// <summary>
    ///     Stores a captured message
    /// </summary>
    Task SaveAsync(CapturedEmail email, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Lists captured messages, newest first
    /// </summary>
    /// <param name="take">Optional maximum number of messages to return</param>
    /// <param name="cancellationToken">Cancellation token</param>
    Task<IReadOnlyList<CapturedEmail>> ListAsync(int? take = null, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Gets a single captured message (including <see cref="CapturedEmail.RawContent" />), or <c>null</c> if not found
    /// </summary>
    Task<CapturedEmail> GetAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Removes all captured messages
    /// </summary>
    Task ClearAsync(CancellationToken cancellationToken = default);
}
