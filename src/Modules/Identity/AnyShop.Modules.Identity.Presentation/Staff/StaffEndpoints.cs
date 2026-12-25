using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Identity.Application.Staff;
using AnyShop.Modules.Identity.Application.Staff.ChangeStaff;
using AnyShop.Modules.Identity.Application.Staff.CreateStaff;
using AnyShop.Modules.Identity.Application.Staff.DisableStaff;
using AnyShop.Modules.Identity.Application.Staff.EnableStaff;
using AnyShop.Modules.Identity.Application.Staff.GetAccountWork;
using AnyShop.Modules.Identity.Application.Staff.GetStaff;
using AnyShop.Modules.Identity.Application.Staff.ResetStaffSignIn;
using AnyShop.Modules.Identity.Domain.Users;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Identity.Presentation.Staff;

internal sealed class StaffEndpoints : IEndpoint
{
    public void Map(IEndpointRouteBuilder api)
    {
        api.MapGet("/staff", async (IQueryHandler<GetStaffQuery, IReadOnlyList<StaffResponse>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetStaffQuery(), ct)).ToOk());
        api.MapGet("/accounts/{id:guid}/work", async (
            Guid id, int? days, IQueryHandler<GetAccountWorkQuery, AccountWorkResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetAccountWorkQuery(id, days ?? 7), ct)).ToOk());
        api.MapPost("/staff", async (CreateStaffCommand command, ICommandHandler<CreateStaffCommand, StaffResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(command, ct)).ToCreated(_ => "/api/staff"));
        api.MapPut("/staff/{id:guid}", async (
            Guid id, ChangeRequest request, ICommandHandler<ChangeStaffCommand, StaffResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(
                new ChangeStaffCommand(id, request.Name, request.RoleId, request.AllLocations, request.LocationIds), ct)).ToOk());
        api.MapPost("/staff/{id:guid}/reset", async (
            Guid id, ResetRequest request, ICommandHandler<ResetStaffSignInCommand, StaffResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new ResetStaffSignInCommand(id, request.Password), ct)).ToOk());
        api.MapPost("/staff/{id:guid}/disable", async (Guid id, ICommandHandler<DisableStaffCommand, StaffResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new DisableStaffCommand(id), ct)).ToOk());
        api.MapPost("/staff/{id:guid}/enable", async (Guid id, ICommandHandler<EnableStaffCommand, StaffResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new EnableStaffCommand(id), ct)).ToOk());
    }

    private sealed record ChangeRequest(string? Name, Guid RoleId, bool AllLocations, List<Guid>? LocationIds);

    private sealed record ResetRequest(string? Password);
}
