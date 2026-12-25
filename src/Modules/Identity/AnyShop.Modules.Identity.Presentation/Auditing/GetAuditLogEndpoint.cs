using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Identity.Application.Auditing.GetAuditLog;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Identity.Presentation.Auditing;

internal sealed class GetAuditLogEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapGet("/audit-log", async (
            long? before, Guid? account, IQueryHandler<GetAuditLogQuery, IReadOnlyList<AuditEntryResponse>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetAuditLogQuery(before, account), ct)).ToOk());
}
