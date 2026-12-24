using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Storefront.Domain.Designer;

namespace AnyShop.Modules.Storefront.Application.Designer;

/// <summary>An AI at a provider, with the key of the shop.</summary>
public interface IDesignerAi
{
    /// <summary>Asks for one word, so a wrong key or model shows up while the owner is still there.</summary>
    Task<Result> TryAsync(DesignerSetup setup, CancellationToken ct);

    /// <summary>Lets the AI work with the tools until it has finished.</summary>
    Task<Result> WorkAsync(DesignerSetup setup, string instructions, string task, DesignerTools tools, CancellationToken ct);
}

public sealed record DesignerSetup(AiProvider Provider, Uri? Address, string Model, string Key);
