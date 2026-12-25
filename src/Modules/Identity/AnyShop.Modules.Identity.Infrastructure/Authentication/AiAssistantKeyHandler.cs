using System.Text.Encodings.Web;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Modules.Identity.Application.Assistants;
using AnyShop.Modules.Identity.Domain.Assistants;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AnyShop.Modules.Identity.Infrastructure.Authentication;

/// <summary>Accepts <c>Authorization: Bearer &lt;key&gt;</c>. Checks the key on every request, so revoking it works at once.</summary>
internal sealed class AiAssistantKeyHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder, IReadDb db, IEmergency emergency, TimeProvider clock)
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
        var assistant = await db.Query<AiAssistant>().SingleOrDefaultAsync(a => a.KeyHash == hash, Context.RequestAborted);
        if (assistant?.CanConnect(clock.GetUtcNow()) != true)
        {
            return AuthenticateResult.Fail("The key is unknown, expired or revoked.");
        }

        // The one thing an assistant does. Everything else is refused, whatever tool or endpoint it finds.
        var actor = assistant.ToActor();
        Context.Features.Set(new Access(actor, IsOwner: false, new HashSet<Permission> { Permission.PrepareConfiguration }, LocationIds: [],
            MaxDiscountPercent: 0, MaxRefund: 0, HasPasskey: false, Confirmation: null));
        return AuthenticateResult.Success(new AuthenticationTicket(SessionClaims.For(actor, Scheme.Name), Scheme.Name));
    }
}
