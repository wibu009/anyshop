using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Orders.Domain.Online;

/// <summary>
/// A carrier that the shop is connected to. AnyShop talks to a known one by itself, with the key of the shop's account there.
/// Any other one reports where the goods are, and both sides know a secret that signs the messages.
/// </summary>
public sealed class CarrierLink
{
    private CarrierLink()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>The same name as on the shipments.</summary>
    public string Name { get; private set; } = null!;

    /// <summary>Which carrier AnyShop talks to, such as "ghn". Empty for one that only reports by itself.</summary>
    public string? Provider { get; private set; }

    /// <summary>The test system of the carrier, or the real one.</summary>
    public string? Environment { get; private set; }

    /// <summary>What the carrier calls the shop, if it wants to know that besides the key.</summary>
    public string? Code { get; private set; }

    /// <summary>Where the carrier fetches the goods. People enter these places at the carrier.</summary>
    public string? PickUpId { get; private set; }
    public string? PickUpText { get; private set; }

    /// <summary>Why the carrier does not talk to the shop any more, for example because the key is over.</summary>
    public string? Problem { get; private set; }

    /// <summary>The web shop asks it for the fee and the day of arrival.</summary>
    public bool IsForCheckout { get; private set; }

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

    /// <param name="secret">The key of the account, encrypted already.</param>
    public static CarrierLink Connect(Guid id, string provider, string name, string environment, string? code, string secret, string pickUpId, string pickUpText, DateTimeOffset now) =>
        new()
        {
            Id = id, Provider = provider, Name = name, Environment = environment, Code = code, Secret = secret, PickUpId = pickUpId, PickUpText = pickUpText,
            IsForCheckout = true, CreatedAt = now,
        };

    /// <summary>Another key of the same account. Everything that is on the way goes on.</summary>
    public void ChangeKey(string? code, string secret) => (Code, Secret, Problem) = (code, secret, null);

    public void Notice(string? problem) => Problem = problem is { Length: > 300 } ? problem[..300] : problem;

    public void UseForCheckout(bool isForCheckout) => IsForCheckout = isForCheckout;

    public void Remove(DateTimeOffset now) => (Secret, IsForCheckout, RemovedAt) = ("", false, now);

    public void Hear(DateTimeOffset now) => LastMessageAt = now;
}
