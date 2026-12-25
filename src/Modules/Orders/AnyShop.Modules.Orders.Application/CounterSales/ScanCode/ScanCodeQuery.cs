using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Orders.Application.CounterSales.ScanCode;

/// <summary>Finds what a cashier scanned or typed: a barcode, an SKU, the label of a scale, or the serial number of a piece at the location.</summary>
[Requires(Permission.Sell, Permission.TakeReturns)]
public sealed record ScanCodeQuery(string? Code, Guid LocationId) : IQuery<ScanResponse>;

/// <param name="Quantity">Only from the label of a scale.</param>
/// <param name="NeedsSerial">The product is counted by serial number, and the code did not say which piece.</param>
public sealed record ScanResponse(
    Guid VariantId, string ProductName, string Options, string Sku, decimal Price, string? Serial, bool NeedsSerial, decimal? Quantity = null);
