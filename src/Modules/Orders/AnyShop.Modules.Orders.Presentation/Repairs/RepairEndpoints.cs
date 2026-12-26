using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Orders.Application.Repairs;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Orders.Presentation.Repairs;

internal sealed class RepairEndpoints : IEndpoint
{
    public void Map(IEndpointRouteBuilder api)
    {
        api.MapGet("/warranties", async (string? text, IQueryHandler<FindWarrantyQuery, IReadOnlyList<SoldThing>> handler, CancellationToken ct) => (await handler.HandleAsync(new FindWarrantyQuery(text), ct)).ToOk());
        api.MapGet("/repairs", async (bool? open, string? text, IQueryHandler<GetRepairsQuery, IReadOnlyList<RepairSummary>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetRepairsQuery(open == true, text), ct)).ToOk());
        api.MapGet("/repairs/{id:guid}", async (Guid id, IQueryHandler<GetRepairQuery, RepairResponse> handler, CancellationToken ct) => (await handler.HandleAsync(new GetRepairQuery(id), ct)).ToOk());
        api.MapPost("/repairs", async (TakeInRepairCommand command, ICommandHandler<TakeInRepairCommand, SaveOutcome> handler, CancellationToken ct) => (await handler.HandleAsync(command, ct)).ToNoContent());
        api.MapPost("/repairs/{id:guid}/steps", async (Guid id, StepBody body, ICommandHandler<MoveRepairCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new MoveRepairCommand(id, body.Id, body.Status, body.Note, body.Estimate, body.PromisedOn, body.IsUnderWarranty), ct)).ToNoContent());
        api.MapPost("/repairs/{id:guid}/parts", async (Guid id, PartsBody body, ICommandHandler<UseForRepairCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new UseForRepairCommand(id, body.Id, body.Goods), ct)).ToNoContent());
        api.MapPost("/repairs/{id:guid}/close", async (Guid id, CloseBody body, ICommandHandler<CloseRepairCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new CloseRepairCommand(id, body.Id, body.IsRepaired, body.Reason), ct)).ToNoContent());
        api.MapPost("/repairs/{id:guid}/link", async (Guid id, LinkBody body, ICommandHandler<NewRepairLinkCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new NewRepairLinkCommand(id, body.TrackingToken), ct)).ToNoContent());
        api.MapPost("/repairs/{id:guid}/remove-contact", async (Guid id, ICommandHandler<ForgetRepairCommand, Guid> handler, CancellationToken ct) => (await handler.HandleAsync(new ForgetRepairCommand(id), ct)).ToNoContent());
    }

    /// <param name="Status">A name of the domain, which this layer does not know.</param>
    private sealed record StepBody(Guid Id, string? Status, string? Note, decimal? Estimate, DateOnly? PromisedOn, bool IsUnderWarranty = false);

    private sealed record PartsBody(Guid Id, List<UsedGoods>? Goods);

    private sealed record LinkBody(string? TrackingToken);

    private sealed record CloseBody(Guid Id, bool IsRepaired, string? Reason);
}
