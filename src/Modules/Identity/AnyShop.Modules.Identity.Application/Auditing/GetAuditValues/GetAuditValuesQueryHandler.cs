using System.Text.Json.Nodes;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Domain.Auditing;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Application.Auditing.GetAuditValues;

internal sealed class GetAuditValuesQueryHandler(IReadDb db) : IQueryHandler<GetAuditValuesQuery, AuditValuesResponse>
{
    public async Task<Result<AuditValuesResponse>> HandleAsync(GetAuditValuesQuery query, CancellationToken ct)
    {
        var values = await db.Query<AuditEntry>().Where(e => e.Id == query.Id).Select(e => new { e.Before, e.After }).SingleOrDefaultAsync(ct);
        return values is null
            ? Error.NotFound("This audit entry does not exist.")
            : new AuditValuesResponse(Parse(values.Before), Parse(values.After));
    }

    private static JsonNode? Parse(string? json) => json is null ? null : JsonNode.Parse(json);
}
