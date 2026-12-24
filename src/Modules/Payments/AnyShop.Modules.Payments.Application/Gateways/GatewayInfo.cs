namespace AnyShop.Modules.Payments.Application.Gateways;

/// <param name="Key">Never changes, because payments refer to it.</param>
/// <param name="Fields">What the shop gets from the provider, such as a merchant code and a secret.</param>
public sealed record GatewayInfo(
    string Key, string Name, string Description, IReadOnlyList<string> Currencies, IReadOnlyList<GatewayField> Fields);

/// <param name="IsSecret">Encrypted when saved, and never shown again.</param>
public sealed record GatewayField(string Key, string Name, string Description, int MaxLength, bool IsSecret);

public enum GatewayEnvironment
{
    /// <summary>A simulator on the developer's own computer. Only in Development.</summary>
    Practice,

    /// <summary>The test system of the provider. No real money.</summary>
    Sandbox,

    Live,
}

/// <summary>The account of the shop at a gateway, with readable secrets. Never save, log or return it.</summary>
public sealed record GatewayAccount(GatewayEnvironment Environment, IReadOnlyDictionary<string, string> Values)
{
    public string this[string field] => Values[field];

    // A record would print its values.
    public override string ToString() => $"Gateway account ({Environment})";
}
