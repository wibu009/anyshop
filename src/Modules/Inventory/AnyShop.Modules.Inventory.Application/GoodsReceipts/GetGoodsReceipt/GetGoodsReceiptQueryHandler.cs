using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Inventory.Domain.GoodsReceipts;
using AnyShop.Modules.Inventory.Domain.Suppliers;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Inventory.Application.GoodsReceipts.GetGoodsReceipt;

internal sealed class GetGoodsReceiptQueryHandler(IReadDb db, IActorNames actorNames, ICurrentAccess access)
    : IQueryHandler<GetGoodsReceiptQuery, ReceiptResponse>
{
    public async Task<Result<ReceiptResponse>> HandleAsync(GetGoodsReceiptQuery query, CancellationToken ct)
    {
        var receipt = await db.Query<GoodsReceipt>().Include(r => r.Lines).SingleOrDefaultAsync(r => r.Id == query.Id, ct);
        if (receipt is null || !access.Get().CanUse(receipt.LocationId))
        {
            return Error.NotFound("This goods receipt does not exist.");
        }

        var seesCosts = access.Get().Has(Permission.ViewCosts);
        var supplier = await db.Query<Supplier>().Where(s => s.Id == receipt.SupplierId).Select(s => s.Name).SingleOrDefaultAsync(ct);
        var names = await actorNames.LoadAsync([receipt.Actor], ct);
        return new ReceiptResponse(receipt.Id, receipt.LocationId, receipt.CreatedAt, names[receipt.Actor],
            [.. receipt.Lines.OrderBy(l => l.Id).Select(l => new ReceiptLineResponse(l.VariantId, l.Quantity, seesCosts ? l.UnitCost : null))], supplier,
            receipt.SupplierReference);
    }
}
