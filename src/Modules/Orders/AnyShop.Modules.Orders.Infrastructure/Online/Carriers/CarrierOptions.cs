namespace AnyShop.Modules.Orders.Infrastructure.Online.Carriers;

/// <summary>
/// The server calls only these addresses. They come from the configuration of the server, never from a person who is signed in
/// (docs/SECURITY.md).
/// </summary>
public sealed record CarrierOptions
{
    public Uri GhnSandbox { get; init; } = new("https://dev-online-gateway.ghn.vn/");
    public Uri GhnLive { get; init; } = new("https://online-gateway.ghn.vn/");
    public Uri GhtkSandbox { get; init; } = new("https://services-staging.ghtklab.com/");
    public Uri GhtkLive { get; init; } = new("https://services.giaohangtietkiem.vn/");

    /// <summary>Only set in Development.</summary>
    public Uri? Simulator { get; init; }

    internal Uri Practice => Simulator ?? throw new InvalidOperationException("The practice system needs Development and Carriers:Simulator.");
}
