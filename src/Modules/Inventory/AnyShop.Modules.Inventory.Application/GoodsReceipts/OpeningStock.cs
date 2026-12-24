using System.Security.Cryptography;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Inventory.Application.GoodsReceipts.ReceiveGoods;

namespace AnyShop.Modules.Inventory.Application.GoodsReceipts;

/// <summary>The first goods of a shop arrive like all later ones, so the ledger, the cost and the books know them.</summary>
internal sealed class OpeningStock(GoodsReceiver receiver, Currency currency) : IOpeningStock
{
    /// <summary>As many as a receipt can have.</summary>
    private const int LinesOfReceipt = 200;

    public async Task<Result> ReceiveAsync(Guid importId, Guid locationId, IReadOnlyList<OpeningStockLine> lines, CancellationToken ct)
    {
        foreach (var (index, part) in lines.Chunk(LinesOfReceipt).Index())
        {
            var command = new ReceiveGoodsCommand(IdOf(importId, index), locationId,
                [.. part.Select(l => new ReceiptLine(l.VariantId, l.Serials is null ? l.Quantity : null, l.UnitCost, l.Serials?.ToList()))]);
            var checks = new InputChecks();
            new ReceiveGoodsCommandValidator(currency).Validate(command, checks);
            if (checks.Error is { } error)
            {
                return error;
            }

            var received = await receiver.ReceiveAsync(command, ct);
            if (!received.IsSuccess)
            {
                return received.Error;
            }
        }

        return Result.Success;
    }

    /// <summary>The same import always makes the same receipts.</summary>
    private static Guid IdOf(Guid importId, int part) => new(SHA256.HashData([.. importId.ToByteArray(), .. BitConverter.GetBytes(part)]).AsSpan(0, 16));
}
