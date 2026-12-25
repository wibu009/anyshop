namespace AnyShop.Modules.Identity.Application.Auditing;

/// <summary>A storage outside the shop. Nobody with an account in the shop can change what is there.</summary>
public interface IAuditStorage
{
    /// <summary>The server that gets the entries, or null if there is none.</summary>
    string? Host { get; }

    /// <summary>Recognizes the address without showing it, because it can contain a secret.</summary>
    string AddressHash { get; }

    /// <param name="lines">One entry in each line, as JSON.</param>
    /// <returns>False if it is not sure that they arrived. Then they are sent again, so an entry can arrive twice.</returns>
    Task<bool> SendAsync(string lines, CancellationToken ct);
}
