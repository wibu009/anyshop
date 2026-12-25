using System.Security.Cryptography;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Inventory.Application.GoodsReceipts.ReceiveGoods;

namespace AnyShop.Modules.Inventory.Application.GoodsReceipts;

/// <summary>The first goods of a shop arrive like all later ones, so the ledger, the cost and the books know them.</summary>
internal sealed class OpeningStock(GoodsReceiver receiver, IUnitOfWork unitOfWork, Currency currency) : IOpeningStock
{
    /// <summary>As many as a receipt can have.</summary>
    private const int LinesOfReceipt = 200;
    private const int SerialsOfReceipt = 500;

    public async Task<Result> ReceiveAsync(Guid importId, Guid locationId, IReadOnlyList<OpeningStockLine> lines, CancellationToken ct)
    {
        foreach (var (index, part) in Split(lines).Index())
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

            // The next receipt can have more pieces of the same product.
            await unitOfWork.SaveChangesAsync(ct);
        }

        return Result.Success;
    }

    private static IEnumerable<List<OpeningStockLine>> Split(IReadOnlyList<OpeningStockLine> lines)
    {
        var (part, serials) = (new List<OpeningStockLine>(), 0);
        foreach (var line in lines.SelectMany(l => l.Serials is null ? [l] : l.Serials.Chunk(SerialsOfReceipt).Select(s => l with { Quantity = s.Length, Serials = s })))
        {
            var more = line.Serials?.Count ?? 0;
            if (part.Count == LinesOfReceipt || serials + more > SerialsOfReceipt)
            {
                yield return part;
                (part, serials) = ([], 0);
            }

            part.Add(line);
            serials += more;
        }

        if (part.Count > 0)
        {
            yield return part;
        }
    }

    /// <summary>The same import always makes the same receipts.</summary>
    private static Guid IdOf(Guid importId, int part) => new(SHA256.HashData([.. importId.ToByteArray(), .. BitConverter.GetBytes(part)]).AsSpan(0, 16));
}
