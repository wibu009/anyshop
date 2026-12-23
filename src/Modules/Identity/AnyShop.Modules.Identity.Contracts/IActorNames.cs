using AnyShop.Common.Domain;

namespace AnyShop.Modules.Identity.Contracts;

public interface IActorNames
{
    /// <summary>Loads the names of all given actors at once.</summary>
    Task<IReadOnlyDictionary<Actor, ActorResponse>> LoadAsync(IEnumerable<Actor> actors, CancellationToken ct);
}
