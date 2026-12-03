using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;

namespace ICG.NetCore.Utilities.Email;

/// <summary>
///     An <see cref="IEmailOutbox" /> that keeps messages in memory; ideal for automated tests.
/// </summary>
public class InMemoryEmailOutbox : IEmailOutbox
{
    private readonly List<CapturedEmail> _messages = new();
    private readonly object _lock = new();
    private readonly int _maxMessages;

    /// <summary>
    ///     Creates an outbox with no message limit
    /// </summary>
    public InMemoryEmailOutbox() : this(0)
    {
    }

    /// <summary>
    ///     DI constructor
    /// </summary>
    public InMemoryEmailOutbox(IOptions<EmailDeliveryOptions> options) : this(options?.Value?.MaxOutboxMessages ?? 0)
    {
    }

    private InMemoryEmailOutbox(int maxMessages)
    {
        _maxMessages = maxMessages;
    }

    /// <inheritdoc />
    public Task SaveAsync(CapturedEmail email, CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            _messages.Add(email);
            if (_maxMessages > 0 && _messages.Count > _maxMessages)
                _messages.RemoveRange(0, _messages.Count - _maxMessages);
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<CapturedEmail>> ListAsync(int? take = null, CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            IEnumerable<CapturedEmail> query = _messages.OrderByDescending(m => m.CapturedAtUtc);
            if (take.HasValue)
                query = query.Take(take.Value);
            return Task.FromResult<IReadOnlyList<CapturedEmail>>(query.ToList());
        }
    }

    /// <inheritdoc />
    public Task<CapturedEmail> GetAsync(string id, CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            return Task.FromResult(_messages.FirstOrDefault(m => m.Id == id));
        }
    }

    /// <inheritdoc />
    public Task ClearAsync(CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            _messages.Clear();
        }

        return Task.CompletedTask;
    }
}
