using System.Collections.Concurrent;

namespace AnyShop.Modules.Identity.Infrastructure.Passkeys;

/// <summary>
/// Remembers what the server asked a browser, until the answer arrives. An answer counts once and only for a few
/// minutes. It lives in memory, because a shop runs as one application; after a restart people simply try again.
/// </summary>
internal sealed class ChallengeStore(TimeProvider clock)
{
    private const int MaxOpen = 10_000;
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);
    private readonly ConcurrentDictionary<Guid, Challenge> _open = new();

    public Guid Add(ChallengePurpose purpose, Guid? userId, string? state)
    {
        var now = clock.GetUtcNow();
        if (_open.Count >= MaxOpen)
        {
            foreach (var old in _open.Where(c => c.Value.ExpiresAt <= now || _open.Count >= MaxOpen).ToList())
            {
                _open.TryRemove(old);
            }
        }

        var id = Guid.NewGuid();
        _open[id] = new Challenge(purpose, userId, state, now + Lifetime);
        return id;
    }

    /// <returns>False if the challenge is unknown, used, too old, or was made for something else.</returns>
    public bool TryTake(Guid id, ChallengePurpose purpose, Guid? userId, out string? state)
    {
        state = null;
        if (!_open.TryRemove(id, out var challenge) || challenge.Purpose != purpose || challenge.UserId != userId
            || clock.GetUtcNow() >= challenge.ExpiresAt)
        {
            return false;
        }

        state = challenge.State;
        return true;
    }

    private sealed record Challenge(ChallengePurpose Purpose, Guid? UserId, string? State, DateTimeOffset ExpiresAt);
}
