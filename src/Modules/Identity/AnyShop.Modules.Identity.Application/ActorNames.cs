using System.Collections.ObjectModel;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Identity.Domain.Assistants;
using AnyShop.Modules.Identity.Domain.Users;
using AnyShop.Modules.Identity.Domain.Workers;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Application;

internal sealed class ActorNames(IReadDb db, IEnumerable<IOtherActors> others) : IActorNames
{
    public async Task<IReadOnlyDictionary<Actor, ActorResponse>> LoadAsync(IEnumerable<Actor> actors, CancellationToken ct)
    {
        var all = actors.Distinct().ToList();
        var ids = all.SelectMany(a => new[] { a.Id, a.OnBehalfOfId ?? a.Id }).Distinct().ToList();
        var emails = await db.Query<User>()
            .Where(u => ids.Contains(u.Id))
            .Select(u => new { u.Id, u.Email })
            .ToDictionaryAsync(u => u.Id, u => u.Email, ct);
        var assistants = await db.Query<AiAssistant>()
            .Where(a => ids.Contains(a.Id))
            .Select(a => new { a.Id, a.Name })
            .ToDictionaryAsync(a => a.Id, a => a.Name, ct);
        var workers = await db.Query<AiWorker>().Where(w => ids.Contains(w.Id)).Select(w => new { w.Id, w.Name }).ToDictionaryAsync(w => w.Id, w => w.Name, ct);
        var named = new Dictionary<Guid, string>();
        if (all.Where(a => a.Type == ActorType.Integration).Select(a => a.Id).ToList() is { Count: > 0 } integrations)
        {
            foreach (var other in others)
            {
                foreach (var (id, name) in await other.FindNamesAsync(integrations, ct))
                {
                    named[id] = name;
                }
            }
        }

        return all.ToDictionary(actor => actor, actor => new ActorResponse(
            actor.Type.ToString(), Name(actor.Id), actor.OnBehalfOfId is { } person ? Name(person) : null));

        string Name(Guid id) =>
            id == Actor.System.Id ? "AnyShop" : id == Actor.Customer.Id ? "Customer" : emails.GetValueOrDefault(id) ?? assistants.GetValueOrDefault(id) ?? workers.GetValueOrDefault(id) ?? named.GetValueOrDefault(id, "Unknown account");
    }
}
