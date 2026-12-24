using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Storefront.Domain.Designer;

namespace AnyShop.Modules.Storefront.Application.Designer;

/// <summary>An AI at a provider, with the key of the shop.</summary>
public interface IDesignerAi
{
    /// <summary>Asks for one word, so a wrong key or model shows up while the owner is still there.</summary>
    Task<Result> TryAsync(DesignerSetup setup, CancellationToken ct);

    /// <summary>The models that this key can use, in the order of the alphabet.</summary>
    Task<Result<IReadOnlyList<string>>> GetModelsAsync(DesignerSetup setup, CancellationToken ct);

    /// <summary>Lets the AI work with the tools until it has finished.</summary>
    Task<Result> WorkAsync(DesignerSetup setup, string instructions, string task, DesignerTools tools, CancellationToken ct);
}

/// <param name="LimitField">How the provider calls the length of an answer.</param>
/// <param name="IsTyped">The owner typed the address, so it must never lead into the network of the server.</param>
public sealed record DesignerSetup(AiDialect Dialect, string LimitField, Uri Address, bool IsTyped, string Model, string Key)
{
    /// <summary>It runs in the network of the server, at the address from its settings.</summary>
    public bool IsLocal { get; init; }
}
