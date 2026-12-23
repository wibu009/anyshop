namespace AnyShop.Modules.Storefront.Contracts;

public interface IMediaLibrary
{
    /// <summary>Whether all of these pictures exist.</summary>
    Task<bool> ExistAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct);
}
