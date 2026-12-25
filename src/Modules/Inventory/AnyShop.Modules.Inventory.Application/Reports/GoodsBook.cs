using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain;
using AnyShop.Modules.Accounting.Contracts;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Inventory.Domain.GoodsReceipts;
using AnyShop.Modules.Inventory.Domain.Stock;
using AnyShop.Modules.Inventory.Domain.Suppliers;
using AnyShop.Modules.Inventory.Domain.WriteOffs;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Inventory.Application.Reports;

/// <summary>The stock ledger at its cost, and what was bought. Goods that only change their location are not in it.</summary>
internal sealed class GoodsBook(IReadDb db, ICatalog catalog, Currency currency) : IBookSource
{
    public async Task<IReadOnlyList<BookLine>> GetAsync(DateTimeOffset from, DateTimeOffset before, CancellationToken ct)
    {
        var receipts = await db.Query<GoodsReceipt>().Include(r => r.Lines).Where(r => r.CreatedAt >= from && r.CreatedAt < before).ToListAsync(ct);
        var suppliers = await db.Query<Supplier>().ToDictionaryAsync(s => s.Id, s => s.Name, ct);
        var writeOffs = await db.Query<StockWriteOff>().Where(w => w.CreatedAt >= from && w.CreatedAt < before).Select(w => new { w.Id, w.Reason, w.Note }).ToDictionaryAsync(w => w.Id, ct);
        var returns = await db.Query<SupplierReturn>().Include(r => r.Lines).Where(r => r.CreatedAt >= from && r.CreatedAt < before).ToListAsync(ct);
        var returnedTo = returns.ToDictionary(r => r.Id, r => r.SupplierId);
        var known = receipts.ToDictionary(r => r.Id);
        var moves = await db.Query<StockMovement>().Where(m => m.CreatedAt >= from && m.CreatedAt < before && m.Reason != MovementReason.Transfer).OrderBy(m => m.Id).ToListAsync(ct);
        var variants = await LoadAsync([.. moves.Select(m => m.VariantId).Distinct()], ct);
        return
        [
            .. receipts.Select(r => new BookLine(Book.Purchases, r.CreatedAt, r.SupplierReference ?? "", "Receipt", $"Goods received, {r.Lines.Count} products")
            {
                // The same way of rounding as below. Goods of one line that went into two batches can differ by the smallest unit (rule 11.5).
                Partner = Supplier(r.SupplierId), Net = r.Lines.Sum(l => currency.Round(l.Quantity * l.UnitCost)),
            }),
            .. returns.Select(r => new BookLine(Book.Purchases, r.CreatedAt, "", "Return", $"Goods sent back, {r.Lines.Count} products") { Partner = Supplier(r.SupplierId), Net = -r.Credit }),
            // The supplier gave more or less than the goods cost. The profit has to know it.
            .. returns.Select(r => (Return: r, Loss: r.Lines.Sum(l => currency.Round(l.Quantity * l.UnitCost)) - r.Credit)).Where(r => r.Loss != 0)
                .Select(r => new BookLine(Book.Expenses, r.Return.CreatedAt, "", "PriceDifference", "Goods sent back for another price than their cost") { Partner = Supplier(r.Return.SupplierId), Net = r.Loss }),
            .. moves.Select(m =>
            {
                var (variant, value, quantity) = (variants[m.VariantId], currency.Round(Math.Abs(m.Quantity) * m.UnitCost), Math.Abs(m.Quantity));
                var isIn = m.Quantity > 0;
                return new BookLine(Book.Goods, m.CreatedAt, m.Reason == MovementReason.Receipt ? known.GetValueOrDefault(m.SourceId)?.SupplierReference ?? "" : "", m.Reason.ToString(), m.Reason switch
                {
                    MovementReason.Receipt => "Goods received",
                    MovementReason.Sale => "Sold",
                    MovementReason.Return => "Came back",
                    MovementReason.SupplierReturn => "Sent back to the supplier",
                    MovementReason.WriteOff => writeOffs.GetValueOrDefault(m.SourceId) is { } w ? string.Join(": ", new[] { w.Reason.ToString(), w.Note }.Where(t => !string.IsNullOrEmpty(t))) : "Written off",
                    _ => isIn ? "Found when counting" : "Missing when counting",
                })
                {
                    SourceId = m.Reason == MovementReason.Sale ? m.SourceId : null, ReturnId = m.Reason == MovementReason.Return ? m.SourceId : null, Partner = m.Reason == MovementReason.Receipt ? Supplier(known.GetValueOrDefault(m.SourceId)?.SupplierId) : m.Reason == MovementReason.SupplierReturn ? Supplier(returnedTo.GetValueOrDefault(m.SourceId)) : null,
                    VariantId = m.VariantId, Product = variant.Label, Sku = variant.Sku, Unit = variant.Unit, In = isIn ? value : 0, Out = isIn ? 0 : value, QuantityIn = isIn ? quantity : 0, QuantityOut = isIn ? 0 : quantity,
                };
            }),
        ];

        string? Supplier(Guid? id) => id is { } known ? suppliers.GetValueOrDefault(known) : null;
    }

    public async Task<IReadOnlyList<BookLine>> GetOpeningAsync(DateTimeOffset before, CancellationToken ct)
    {
        var decimals = currency.Decimals;
        var levels = await db.Query<StockMovement>().Where(m => m.CreatedAt < before && m.Reason != MovementReason.Transfer).GroupBy(m => m.VariantId)
            .Select(g => new { g.Key, Quantity = g.Sum(m => m.Quantity), Value = g.Sum(m => Math.Round(m.Quantity * m.UnitCost, decimals)) }).Where(g => g.Quantity != 0 || g.Value != 0).ToListAsync(ct);
        var variants = await LoadAsync([.. levels.Select(l => l.Key)], ct);
        return levels.ConvertAll(l => new BookLine(Book.Goods, before, "", "Opening", "Opening balance")
        {
            VariantId = l.Key, Product = variants[l.Key].Label, Sku = variants[l.Key].Sku, Unit = variants[l.Key].Unit, In = l.Value, QuantityIn = l.Quantity,
        });
    }

    private async Task<IReadOnlyDictionary<Guid, VariantInfo>> LoadAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) => (await catalog.GetVariantsAsync(ids, ct)).Value;
}
