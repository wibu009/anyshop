namespace AnyShop.Modules.Identity.Contracts;

/// <summary>For something that the owner should not have to find by chance.</summary>
public interface IOwnerMessages
{
    /// <summary>Goes out after the current transaction, to the address where the owner gets all messages of the shop.</summary>
    Task TellAsync(string subject, string body, CancellationToken ct);
}
