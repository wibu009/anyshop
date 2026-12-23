using AnyShop.Common.Domain;

namespace AnyShop.Modules.Identity.Contracts;

public interface IActorNames
{
    /// <summary>Loads the names of all given actors at once and returns a function that looks them up.</summary>
    Task<Func<Actor, ActorResponse>> LoadAsync(IEnumerable<Actor> actors, CancellationToken ct);
}
