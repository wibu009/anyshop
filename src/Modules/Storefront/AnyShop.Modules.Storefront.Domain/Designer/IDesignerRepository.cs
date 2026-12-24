namespace AnyShop.Modules.Storefront.Domain.Designer;

public interface IDesignerRepository
{
    /// <summary>The longest employed comes first.</summary>
    Task<IReadOnlyList<DesignerAccount>> GetAllAsync(CancellationToken ct);
    Task<DesignerAccount?> FindAsync(Guid id, CancellationToken ct);

    /// <summary>Forgets the key for good.</summary>
    void Remove(DesignerAccount account);
    void Add(DesignerAccount account);
}
