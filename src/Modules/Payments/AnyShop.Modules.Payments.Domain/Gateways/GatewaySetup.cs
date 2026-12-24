namespace AnyShop.Modules.Payments.Domain.Gateways;

/// <summary>
/// The account of the shop at a payment gateway. Other keys are a new setup, and the old one stays: only it can pay back
/// what came in through it.
/// </summary>
public sealed class GatewaySetup
{
    private GatewaySetup()
    {
    }

    public Guid Id { get; private set; }
    public string Gateway { get; private set; } = null!;
    public string Environment { get; private set; } = null!;

    /// <summary>What everybody may see, such as the merchant code. JSON.</summary>
    public string Values { get; private set; } = null!;

    /// <summary>Encrypted. Null after the owner removed it.</summary>
    public string? Secrets { get; private set; }

    /// <summary>False once other keys replaced it.</summary>
    public bool IsCurrent { get; private set; }

    /// <summary>A test payment went all the way, so the keys are right.</summary>
    public DateTimeOffset? TestedAt { get; private set; }
    public bool IsEnabled { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public static GatewaySetup Create(string gateway, string environment, string values, string secrets, DateTimeOffset now) =>
        new()
        {
            Id = Guid.CreateVersion7(), Gateway = gateway, Environment = environment, Values = values, Secrets = secrets, IsCurrent = true, CreatedAt = now,
        };

    public void Replace() => (IsCurrent, IsEnabled) = (false, false);

    public void Remove() => (IsCurrent, IsEnabled, Secrets) = (false, false, null);

    public void PassTest(DateTimeOffset now) => TestedAt ??= now;

    public void Enable(bool isEnabled) => IsEnabled = isEnabled;
}
