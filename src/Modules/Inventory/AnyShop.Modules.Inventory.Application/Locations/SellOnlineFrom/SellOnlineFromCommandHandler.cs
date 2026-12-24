using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Inventory.Domain.Locations;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Inventory.Application.Locations.SellOnlineFrom;

internal sealed class SellOnlineFromCommandHandler(ILocationRepository locations, ICurrentAccess access, IAuditLog audit, IUnitOfWork unitOfWork)
    : ICommandHandler<SellOnlineFromCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(SellOnlineFromCommand command, CancellationToken ct)
    {
        // Like publishing a configuration, this is a decision for a person.
        if (!access.Get().Actor.IsHuman)
        {
            return AccessErrors.PeopleOnly;
        }

        var all = await locations.GetAllAsync(ct);
        if (all.SingleOrDefault(l => l.Id == command.LocationId) is not { } chosen || !access.Get().CanUse(chosen.Id))
        {
            return LocationErrors.NotChosen;
        }

        if ((await locations.LockAsync(chosen.Id, ct))!.ClosedAt is not null)
        {
            return LocationErrors.Closed;
        }

        if (!chosen.SellsOnline)
        {
            foreach (var location in all)
            {
                location.SellOnline(false);
            }

            // First off, then on: the database never accepts two.
            await unitOfWork.SaveChangesAsync(ct);
            chosen.SellOnline(true);

            audit.Record(new AuditEvent("location.sells-online", "Location", chosen.Id.ToString(), $"The web shop now sells from \"{chosen.Name}\""));
        }

        return chosen.Id;
    }
}
