namespace AnyShop.Modules.Configuration.Contracts;

/// <summary>Things of customers that are still here, and warranties that the shop gave. Turning repairs off does not make them go away (rule 9.1).</summary>
public interface IOpenRepairs
{
    Task<bool> AnyAsync(CancellationToken ct);
}
