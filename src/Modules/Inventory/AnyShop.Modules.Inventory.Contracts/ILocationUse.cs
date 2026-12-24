namespace AnyShop.Modules.Inventory.Contracts;

/// <summary>A module that can still need a location. The location cannot be closed as long as one of them says why not.</summary>
public interface ILocationUse
{
    /// <returns>What somebody has to do first, in words. Null if nothing is open there.</returns>
    Task<string?> FindReasonAsync(Guid locationId, CancellationToken ct);
}
