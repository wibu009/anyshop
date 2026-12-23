using System.Collections.Concurrent;

namespace AnyShop.Modules.Orders.Application.Online;

/// <summary>
/// Order numbers follow each other, so someone who knows a phone number could try them all. The limit for an address
/// does not stop many addresses, so there is one for every phone number as well.
/// </summary>
internal sealed class PhoneGuesses(TimeProvider clock)
{
    private const int MaxTries = 10;
    private const int MaxPhones = 10_000;
    private static readonly TimeSpan Window = TimeSpan.FromHours(1);
    private readonly ConcurrentDictionary<string, (DateTimeOffset Start, int Count)> _tries = new();

    public bool MayTry(string phone)
    {
        var now = clock.GetUtcNow();
        if (_tries.Count >= MaxPhones)
        {
            foreach (var old in _tries.Where(t => now - t.Value.Start > Window))
            {
                _tries.TryRemove(old);
            }
        }

        return _tries.AddOrUpdate(phone, _ => (now, 1), (_, t) => now - t.Start > Window ? (now, 1) : (t.Start, t.Count + 1)).Count <= MaxTries;
    }
}
