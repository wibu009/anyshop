using AnyShop.Common.Application;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Inventory.Domain.Counts;
using AnyShop.Modules.Inventory.Domain.Locations;
using AnyShop.Modules.Inventory.Domain.Reorder;
using AnyShop.Modules.Inventory.Domain.Stock;
using AnyShop.Modules.Inventory.Domain.Transfers;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Inventory.Application.Locations.ChangeLocation;

internal sealed class SaveLocationCommandHandler(ILocationRepository locations, ICurrentAccess access, IAuditLog audit, IUnitOfWork unitOfWork)
    : ICommandHandler<SaveLocationCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(SaveLocationCommand command, CancellationToken ct)
    {
        // Like publishing a configuration, this is a decision for a person.
        if (!access.Get().Actor.IsHuman)
        {
            return AccessErrors.PeopleOnly;
        }

        var existing = await locations.LockAsync(command.Id, ct);
        // Whoever only works at some locations neither changes the others nor adds one that they could not see.
        if (existing is null ? access.Get().LocationIds is not null : !access.Get().CanUse(existing.Id))
        {
            return LocationErrors.NotYours;
        }

        if (existing is null && (!command.IsNew || command.Id == Guid.Empty || command.Id == Location.InTransitId))
        {
            return LocationErrors.NotFound;
        }

        if (existing is null)
        {
            var created = Location.Create(command.Id, command.Name, command.Address, command.Latitude, command.Longitude);
            if (!created.IsSuccess)
            {
                return created.Error;
            }

            locations.Add(created.Value);
            audit.Record(new AuditEvent("location.added", "Location", command.Id.ToString(), $"Added the location \"{created.Value.Name}\""));
        }
        else
        {
            var before = new { existing.Name, existing.Address, existing.Latitude, existing.Longitude };
            var changed = existing.Change(command.Name, command.Address, command.Latitude, command.Longitude);
            if (!changed.IsSuccess)
            {
                return changed.Error;
            }

            // The answer to the first try got lost.
            var after = new { existing.Name, existing.Address, existing.Latitude, existing.Longitude };
            if (before.Equals(after))
            {
                return existing.Id;
            }

            if (command.IsNew)
            {
                return LocationErrors.IdTaken;
            }

            audit.Record(new AuditEvent("location.changed", "Location", command.Id.ToString(), $"Changed the location \"{before.Name}\"") { Before = before, After = after });
        }

        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (UniqueConstraintException e) when (e.Constraint == UniqueConstraints.LocationName)
        {
            return LocationErrors.NameTaken;
        }

        return command.Id;
    }
}

internal sealed class CloseLocationCommandHandler(
    ILocationRepository locations, IReorderRepository suggestions, IReadDb db, IEnumerable<ILocationUse> uses, ICurrentAccess access, IAuditLog audit, TimeProvider clock)
    : ICommandHandler<CloseLocationCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(CloseLocationCommand command, CancellationToken ct)
    {
        if (!access.Get().Actor.IsHuman)
        {
            return AccessErrors.PeopleOnly;
        }

        if (await locations.LockAsync(command.Id, ct) is not { } location || !access.Get().CanUse(location.Id))
        {
            return LocationErrors.NotFound;
        }

        if (command.IsClosed == location.ClosedAt is not null)
        {
            return location.Id;
        }

        if (command.IsClosed)
        {
            if (await FindReasonAsync(location, ct) is { } reason)
            {
                return LocationErrors.StillInUse(reason);
            }

            foreach (var suggestion in await suggestions.GetOpenAtAsync(location.Id, ct))
            {
                suggestion.Replace();
            }

            location.Close(clock.GetUtcNow());
            audit.Record(new AuditEvent("location.closed", "Location", location.Id.ToString(), $"Closed the location \"{location.Name}\""));
        }
        else
        {
            location.OpenAgain();
            audit.Record(new AuditEvent("location.opened", "Location", location.Id.ToString(), $"Opened the location \"{location.Name}\" again"));
        }

        return location.Id;
    }

    private async Task<string?> FindReasonAsync(Location location, CancellationToken ct)
    {
        var id = location.Id;
        if (location.SellsOnline)
        {
            return "The web shop sells from this location. Choose another one for it first.";
        }

        foreach (var use in uses)
        {
            if (await use.FindReasonAsync(id, ct) is { } reason)
            {
                return reason;
            }
        }

        return await db.Query<StockTransfer>().AnyAsync(t => t.ClosedAt == null && (t.FromId == id || t.ToId == id), ct)
                ? "Goods are still on their way from or to this location. Receive them first."
            : await db.Query<StockCount>().AnyAsync(c => c.LocationId == id && c.Status == CountStatus.Open, ct)
                ? "Somebody counts the stock there. Finish or cancel the count first."
            : await db.Query<StockLevel>().AnyAsync(l => l.LocationId == id && (l.OnHand != 0 || l.Reserved != 0), ct)
                ? "There are still goods at this location. Send them to another one first."
            : null;
    }
}
