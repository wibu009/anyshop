using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Identity.Application.Auditing.GetAuditValues;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Identity.Presentation.Auditing;

internal sealed class GetAuditValuesEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapGet("/audit-log/{id:long}/values", async (
            long id, IQueryHandler<GetAuditValuesQuery, AuditValuesResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetAuditValuesQuery(id), ct)).ToOk());
}
