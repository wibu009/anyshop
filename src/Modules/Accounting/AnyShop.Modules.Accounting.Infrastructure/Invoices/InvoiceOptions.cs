namespace AnyShop.Modules.Accounting.Infrastructure.Invoices;

/// <summary>
/// The server calls only these addresses. They come from the configuration of the server, never from a person who is signed in
/// (docs/SECURITY.md).
/// </summary>
public sealed record InvoiceOptions
{
    public Uri Viettel { get; init; } = new("https://api-vinvoice.viettel.vn/");

    /// <summary>Only set in Development.</summary>
    public Uri? Simulator { get; init; }

    internal Uri Practice => Simulator ?? throw new InvalidOperationException("The practice system needs Development and Invoices:Simulator.");
}
