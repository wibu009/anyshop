namespace AnyShop.Modules.Storefront.Domain.Designer;

public interface IDesignerRepository
{
    Task<DesignerAccount?> FindAsync(CancellationToken ct);

    /// <summary>Forgets the key for good.</summary>
    void Remove(DesignerAccount account);
    void Add(DesignerAccount account);
}
