using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Identity.Application.Roles;
using AnyShop.Modules.Identity.Application.Roles.GetRoles;
using AnyShop.Modules.Identity.Application.Roles.SaveRole;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Identity.Presentation.Staff;

internal sealed class RoleEndpoints : IEndpoint
{
    public void Map(IEndpointRouteBuilder api)
    {
        api.MapGet("/roles", async (IQueryHandler<GetRolesQuery, RolesResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetRolesQuery(), ct)).ToOk());
        api.MapPost("/roles", async (Request request, ICommandHandler<SaveRoleCommand, RoleResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(request.ToCommand(id: null), ct)).ToCreated(_ => "/api/roles"));
        api.MapPut("/roles/{id:guid}", async (Guid id, Request request, ICommandHandler<SaveRoleCommand, RoleResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(request.ToCommand(id), ct)).ToOk());
    }

    private sealed record Request(string? Name, List<string>? Permissions, decimal? MaxDiscountPercent, decimal? MaxRefund, bool NeedsSecondStep = false)
    {
        public SaveRoleCommand ToCommand(Guid? id) => new(id, Name, Permissions, MaxDiscountPercent, MaxRefund, NeedsSecondStep);
    }
}
