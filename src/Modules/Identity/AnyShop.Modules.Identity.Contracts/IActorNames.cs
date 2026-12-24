using AnyShop.Common.Domain;

namespace AnyShop.Modules.Identity.Contracts;

/// <summary>A module that has actors of its own, such as carriers, says what they are called.</summary>
public interface IOtherActors
{
    /// <summary>IDs that are unknown are missing in the answer.</summary>
    Task<IReadOnlyDictionary<Guid, string>> FindNamesAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct);
}

public interface IActorNames
{
    /// <summary>Loads the names of all given actors at once.</summary>
    Task<IReadOnlyDictionary<Actor, ActorResponse>> LoadAsync(IEnumerable<Actor> actors, CancellationToken ct);
}
