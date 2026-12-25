using System.Text.Encodings.Web;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Modules.Identity.Application.Assistants;
using AnyShop.Modules.Identity.Application.Workers;
using AnyShop.Modules.Identity.Domain.Users;
using AnyShop.Modules.Identity.Domain.Workers;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AnyShop.Modules.Identity.Infrastructure.Authentication;

/// <summary>
/// Accepts the key of an AI worker, and counts the request. A locked worker does not get past this point, although its
/// key is right.
/// </summary>
internal sealed class AiWorkerKeyHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder, IReadDb db, IEmergency emergency, IWorkerGate gate)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    private const string Bearer = "Bearer ";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var header = Request.Headers.Authorization.ToString();
        if (!header.StartsWith(Bearer, StringComparison.OrdinalIgnoreCase))
        {
            return AuthenticateResult.NoResult();
        }

        if (await emergency.IsStoppedAsync(Context.RequestAborted))
        {
            return AuthenticateResult.Fail("The owner has stopped the shop.");
        }

        var hash = AssistantKeys.Hash(header[Bearer.Length..].Trim());
        // Without its responsible person, a worker has nobody to answer for it.
        var id = await db.Query<AiWorker>().Where(w => w.KeyHash == hash && w.LockedAt == null && w.ClosedAt == null && db.Query<User>().Any(u => u.Id == w.ResponsibleUserId && !u.IsDisabled))
            .Select(w => (Guid?)w.Id).SingleOrDefaultAsync(Context.RequestAborted);
        if (id is null || await gate.EnterAsync(id.Value, hash, Context.RequestAborted) is not { } worker)
        {
            return AuthenticateResult.Fail("The key is unknown, expired or replaced, or the worker is locked or closed.");
        }

        var actor = worker.ToActor();
        Context.Features.Set(new Access(actor, IsOwner: false, new HashSet<Permission>(), LocationIds: null, MaxDiscountPercent: 0, MaxRefund: 0,
            HasPasskey: false, Confirmation: null, Job: worker.Job));
        return AuthenticateResult.Success(new AuthenticationTicket(SessionClaims.For(actor, Scheme.Name), Scheme.Name));
    }
}
