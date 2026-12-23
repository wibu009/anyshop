using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Domain.Assistants;
using AnyShop.Modules.Identity.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Application.Assistants.GetAiAssistants;

internal sealed class GetAiAssistantsQueryHandler(IReadDb db) : IQueryHandler<GetAiAssistantsQuery, IReadOnlyList<AiAssistantResponse>>
{
    public async Task<Result<IReadOnlyList<AiAssistantResponse>>> HandleAsync(GetAiAssistantsQuery query, CancellationToken ct) =>
        await db.Query<AiAssistant>()
            .Join(db.Query<User>(), a => a.ResponsibleUserId, u => u.Id, (a, u) => new { Assistant = a, u.Email })
            .OrderByDescending(x => x.Assistant.CreatedAt)
            .Select(x => new AiAssistantResponse(x.Assistant.Id, x.Assistant.Name, x.Email, x.Assistant.CreatedAt,
                x.Assistant.ExpiresAt, x.Assistant.RevokedAt))
            .ToListAsync(ct);
}
