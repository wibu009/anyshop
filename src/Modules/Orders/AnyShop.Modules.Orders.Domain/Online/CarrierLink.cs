using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Orders.Domain.Online;

/// <summary>A carrier that reports by itself where the goods are. Both sides know a secret that signs the messages.</summary>
public sealed class CarrierLink
{
    private CarrierLink()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>The same name as on the shipments.</summary>
    public string Name { get; private set; } = null!;

    /// <summary>Encrypted. Nobody ever sees it again.</summary>
    public string Secret { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? LastMessageAt { get; private set; }

    /// <summary>It stays after that, because the history of orders names it. Only its secret is gone.</summary>
    public DateTimeOffset? RemovedAt { get; private set; }

    public static Result<CarrierLink> Create(Guid id, string? name, string? secret, Func<string, string> close, DateTimeOffset now)
    {
        var checks = new InputChecks();
        var carrier = checks.Text(name, "name", "The name", 100);
        checks.That(secret is { Length: >= 24 and <= 200 }, "secret", "The secret needs 24 to 200 characters.");
        return checks.Error is { } error ? error : new CarrierLink { Id = id, Name = carrier, Secret = close(secret!), CreatedAt = now };
    }

    public void Remove(DateTimeOffset now) => (Secret, RemovedAt) = ("", now);

    public void Hear(DateTimeOffset now) => LastMessageAt = now;
}
