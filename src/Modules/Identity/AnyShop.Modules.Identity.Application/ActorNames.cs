using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Identity.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Application;

internal sealed class ActorNames(IReadDb db) : IActorNames
{
    public async Task<Func<Actor, ActorResponse>> LoadAsync(IEnumerable<Actor> actors, CancellationToken ct)
    {
        var ids = actors.SelectMany(a => new[] { a.Id, a.OnBehalfOfId ?? a.Id }).Distinct().ToList();
        var emails = await db.Query<User>()
            .Where(u => ids.Contains(u.Id))
            .Select(u => new { u.Id, u.Email })
            .ToDictionaryAsync(u => u.Id, u => u.Email, ct);
        return actor => new ActorResponse(
            actor.Type.ToString(), Name(actor.Id), actor.OnBehalfOfId is { } person ? Name(person) : null);

        string Name(Guid id) => emails.GetValueOrDefault(id, "Unknown account");
    }
}
