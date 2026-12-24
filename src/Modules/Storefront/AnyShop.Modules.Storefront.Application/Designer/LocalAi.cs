using AnyShop.Modules.Storefront.Domain.Designer;

namespace AnyShop.Modules.Storefront.Application.Designer;

/// <summary>
/// The address of an AI in the network of the server. Whoever runs the server sets it. The owner cannot type it in the
/// browser: with a stolen session, somebody could look around in that network.
/// </summary>
public sealed record LocalAi(Uri? Address)
{
    public IReadOnlyList<AiProvider> Providers { get; } = Address is null ? AiProviders.All : [.. AiProviders.All, AiProviders.Local(Address)];

    public AiProvider? Find(string? key) => Providers.SingleOrDefault(p => p.Key == key);
}
