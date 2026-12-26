namespace AnyShop.Modules.Configuration.Contracts;

/// <summary>What the shop still has of its customers. Turning repairs off does not make it go away (rule 9.1).</summary>
public interface IOpenRepairs
{
    Task<bool> AnyAsync(CancellationToken ct);
}
