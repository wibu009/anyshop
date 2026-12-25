using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Inventory.Domain.Stock;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Inventory.Application.Stock;

/// <summary>
/// Somebody typed a wrong number or date when the goods arrived. The ledger stays as it is, because it only names the batch, and
/// the audit log says who changed what (rule 2.16).
/// </summary>
[Requires(Permission.AdjustStock)]
public sealed record CorrectBatchCommand(Guid Id, string? Code, DateOnly? ExpiresOn) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"batch:{Id}";
}

internal sealed class CorrectBatchCommandHandler(IReadDb db, IStockRepository stock, ICatalog catalog, ICurrentAccess access, IAuditLog audit) : ICommandHandler<CorrectBatchCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(CorrectBatchCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        var code = checks.OptionalText(command.Code, "code", "The batch", 50) ?? "";
        checks.That(command.ExpiresOn is { Year: >= 2000 and <= 2200 }, "expiresOn", "This is not a date on a box.");
        if (checks.Error is { } error)
        {
            return error;
        }

        if (await db.Query<StockBatch>().SingleOrDefaultAsync(b => b.Id == command.Id, ct) is not { } wrong || !access.Get().CanUse(wrong.LocationId) || wrong.ExpiresOn == DateOnly.MaxValue)
        {
            return StockErrors.BatchNotFound;
        }

        var variants = await catalog.LockVariantsAsync([wrong.VariantId], ct);
        if (!variants.IsSuccess)
        {
            return variants.Error;
        }

        // The same boxes can be at several locations and on the road.
        var ids = await db.Query<StockBatch>().Where(b => b.VariantId == wrong.VariantId && b.Code == wrong.Code && b.ExpiresOn == wrong.ExpiresOn).Select(b => b.Id).ToListAsync(ct);
        if ((code, command.ExpiresOn!.Value) != (wrong.Code, wrong.ExpiresOn) && await db.Query<StockBatch>().AnyAsync(b => b.VariantId == wrong.VariantId && b.Code == code && b.ExpiresOn == command.ExpiresOn, ct))
        {
            return StockErrors.BatchExists;
        }

        foreach (var batch in (await stock.GetBatchesAsync(ids, ct)).Values)
        {
            batch.Correct(code, command.ExpiresOn.Value);
        }

        audit.Record(new AuditEvent("batch.corrected", "StockBatch", command.Id.ToString(), $"Corrected a batch of {variants.Value[wrong.VariantId].Sku}")
        {
            Before = new { wrong.Code, wrong.ExpiresOn }, After = new { Code = code, command.ExpiresOn },
        });
        return command.Id;
    }
}
