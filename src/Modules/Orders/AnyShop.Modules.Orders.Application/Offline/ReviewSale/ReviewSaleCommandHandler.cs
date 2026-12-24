using System.Text.Json;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Orders.Application.Offline.SyncSale;
using AnyShop.Modules.Orders.Domain.Offline;

namespace AnyShop.Modules.Orders.Application.Offline.ReviewSale;

internal sealed class ReviewSaleCommandHandler(IOfflineRepository offline, OfflineBooks books, ICurrentAccess currentAccess, IAuditLog audit, TimeProvider clock)
    : ICommandHandler<ReviewSaleCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(ReviewSaleCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        var note = checks.OptionalText(command.Note, "note", "The note", 300);
        if (checks.Error is { } error)
        {
            return error;
        }

        var access = currentAccess.Get();
        if (!access.Actor.IsHuman)
        {
            return AccessErrors.PeopleOnly;
        }

        if (await offline.FindSaleAsync(command.Id, ct) is not { } sale || await offline.FindTillAsync(sale.TillId, ct) is not { } till
            || !access.CanUse(till.LocationId))
        {
            return OfflineErrors.SaleNotFound;
        }

        if (!command.IsReal && note is null)
        {
            return OfflineErrors.ReasonNeeded;
        }

        var wasWaiting = sale.Status == OfflineSaleStatus.Waiting;
        var reviewed = sale.Review(command.IsReal, note, access.Actor, clock.GetUtcNow());
        if (!reviewed.IsSuccess)
        {
            return reviewed.Error;
        }

        if (command.IsReal && wasWaiting)
        {
            var recorded = await books.RecordAsync(sale, till, JsonSerializer.Deserialize<SyncSaleCommand>(sale.Content)!, ct);
            if (!recorded.IsSuccess)
            {
                return recorded.Error;
            }

            if (sale.Problems.Count == 0)
            {
                sale.Settle(access.Actor, clock.GetUtcNow());
            }
        }

        audit.Record(new AuditEvent("offline-sale.reviewed", "Order", sale.Id.ToString(), !command.IsReal ? $"Said that the offline sale {sale.Number} did not happen"
            : wasWaiting ? $"Recorded the offline sale {sale.Number}" : $"Looked at the offline sale {sale.Number}") { After = note is null ? null : new { Note = note } });
        return sale.Id;
    }
}
