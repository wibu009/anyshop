using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Domain.Passkeys;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Application.Passkeys.GetPasskeys;

internal sealed class GetPasskeysQueryHandler(IReadDb db, ICurrentAccess access) : IQueryHandler<GetPasskeysQuery, IReadOnlyList<PasskeyResponse>>
{
    public async Task<Result<IReadOnlyList<PasskeyResponse>>> HandleAsync(GetPasskeysQuery query, CancellationToken ct)
    {
        var userId = access.Get().Actor.Id;
        return await db.Query<Passkey>().Where(p => p.UserId == userId).OrderBy(p => p.CreatedAt)
            .Select(p => new PasskeyResponse(p.Id, p.Name, p.CreatedAt, p.LastUsedAt)).ToListAsync(ct);
    }
}
