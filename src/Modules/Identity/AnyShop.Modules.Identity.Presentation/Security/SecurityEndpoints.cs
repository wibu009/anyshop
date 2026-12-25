using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Identity.Application.Security;
using AnyShop.Modules.Identity.Application.Security.CancelChange;
using AnyShop.Modules.Identity.Application.Security.CancelChangeByLink;
using AnyShop.Modules.Identity.Application.Security.ChangeNotificationEmail;
using AnyShop.Modules.Identity.Application.Security.ChangePayoutAccount;
using AnyShop.Modules.Identity.Application.Security.ChangeRefundLimit;
using AnyShop.Modules.Identity.Application.Security.GetSecurity;
using AnyShop.Modules.Identity.Application.Security.StopShop;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Identity.Presentation.Security;

internal sealed class SecurityEndpoints : IEndpoint
{
    public void Map(IEndpointRouteBuilder api)
    {
        api.MapGet("/security", async (IQueryHandler<GetSecurityQuery, SecurityResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetSecurityQuery(), ct)).ToOk());
        api.MapPost("/security/stop", async (ICommandHandler<StopShopCommand, DateTimeOffset> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new StopShopCommand(), ct)).ToNoContent());
        api.MapPost("/security/resume", async (ICommandHandler<ResumeShopCommand, bool> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new ResumeShopCommand(), ct)).ToNoContent());
        api.MapPut("/security/daily-refund-limit", async (
            ChangeRefundLimitCommand command, ICommandHandler<ChangeRefundLimitCommand, ChangeOutcome> handler, CancellationToken ct) =>
            (await handler.HandleAsync(command, ct)).ToOk());
        api.MapPut("/security/payout-account", async (
            ChangePayoutAccountCommand command, ICommandHandler<ChangePayoutAccountCommand, ChangeOutcome> handler, CancellationToken ct) =>
            (await handler.HandleAsync(command, ct)).ToOk());
        api.MapPut("/security/notification-email", async (
            ChangeNotificationEmailCommand command, ICommandHandler<ChangeNotificationEmailCommand, ChangeOutcome> handler, CancellationToken ct) =>
            (await handler.HandleAsync(command, ct)).ToOk());
        api.MapPost("/security/changes/{id:guid}/cancel", async (
            Guid id, ICommandHandler<CancelChangeCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new CancelChangeCommand(id), ct)).ToNoContent());
        api.MapPost("/security/cancel-by-link", async (
            CancelChangeByLinkCommand command, ICommandHandler<CancelChangeByLinkCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(command, ct)).ToNoContent())
            .AllowAnonymous().RequireRateLimiting(RateLimits.Guess);
    }
}
