using AnyShop.Common.Application;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Application.Users.GetCurrentUser;

internal sealed class GetCurrentUserQueryHandler(IReadDb db, ICurrentActor currentActor)
    : IQueryHandler<GetCurrentUserQuery, UserResponse>
{
    public async Task<Result<UserResponse>> HandleAsync(GetCurrentUserQuery query, CancellationToken ct)
    {
        var id = currentActor.Get().Id;
        return await db.Query<User>()
            .Where(u => u.Id == id)
            .Select(u => new UserResponse(u.Id, u.Email, u.Type.ToString()))
            .SingleAsync(ct);
    }
}
