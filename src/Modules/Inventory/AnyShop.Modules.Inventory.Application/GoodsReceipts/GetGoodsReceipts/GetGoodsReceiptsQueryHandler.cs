using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Inventory.Application.GoodsReceipts.GetGoodsReceipt;
using AnyShop.Modules.Inventory.Domain.GoodsReceipts;
using AnyShop.Modules.Inventory.Domain.Suppliers;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Inventory.Application.GoodsReceipts.GetGoodsReceipts;

internal sealed class GetGoodsReceiptsQueryHandler(IReadDb db, IActorNames actorNames, ICurrentAccess access)
    : IQueryHandler<GetGoodsReceiptsQuery, IReadOnlyList<ReceiptResponse>>
{
    private const int PageSize = 100;

    public async Task<Result<IReadOnlyList<ReceiptResponse>>> HandleAsync(GetGoodsReceiptsQuery query, CancellationToken ct)
    {
        var (locationIds, seesCosts) = (access.Get().LocationIds, access.Get().Has(Permission.ViewCosts));
        var receipts = db.Query<GoodsReceipt>().Where(r => locationIds == null || locationIds.Contains(r.LocationId));
        if (query.Before is { } lastId)
        {
            var lastTime = await db.Query<GoodsReceipt>().Where(r => r.Id == lastId).Select(r => r.CreatedAt).SingleOrDefaultAsync(ct);
            receipts = receipts.Where(r => r.CreatedAt < lastTime || (r.CreatedAt == lastTime && r.Id.CompareTo(lastId) < 0));
        }

        var page = await receipts.Include(r => r.Lines).OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id).Take(PageSize).ToListAsync(ct);
        var supplierIds = page.Select(r => r.SupplierId).ToList();
        var suppliers = await db.Query<Supplier>().Where(s => supplierIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Name, ct);
        var names = await actorNames.LoadAsync(page.Select(r => r.Actor), ct);
        return page.ConvertAll(r => new ReceiptResponse(r.Id, r.LocationId, r.CreatedAt, names[r.Actor],
            [.. r.Lines.OrderBy(l => l.Id).Select(l => new ReceiptLineResponse(l.VariantId, l.Quantity, seesCosts ? l.UnitCost : null))],
            r.SupplierId is { } id ? suppliers[id] : null, r.SupplierReference));
    }
}
