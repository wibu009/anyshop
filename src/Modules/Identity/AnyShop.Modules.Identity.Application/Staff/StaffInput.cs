using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Domain.Roles;
using AnyShop.Modules.Identity.Domain.Users;
using AnyShop.Modules.Inventory.Contracts;

namespace AnyShop.Modules.Identity.Application.Staff;

/// <summary>Checks where and as what someone works.</summary>
internal sealed class StaffInput(IRoleRepository roles, IInventory inventory)
{
    private const int MaxLocations = 200;

    public async Task<Result<StaffWork>> ReadAsync(Guid roleId, bool allLocations, IReadOnlyCollection<Guid>? locationIds, CancellationToken ct)
    {
        if (await roles.FindAsync(roleId, ct) is null)
        {
            return Error.InvalidField("roleId", "Choose a role.");
        }

        var ids = allLocations ? [] : (locationIds ?? []).Distinct().ToList();
        if (!allLocations && ids.Count is 0 or > MaxLocations)
        {
            return Error.InvalidField("locationIds", "Choose at least one location.");
        }

        foreach (var id in ids)
        {
            var location = await inventory.CheckLocationAsync(id, ct, alsoClosed: true);
            if (!location.IsSuccess)
            {
                return location.Error;
            }
        }

        return new StaffWork(roleId, allLocations, ids);
    }
}
