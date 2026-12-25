using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Domain.Authenticators;
using AnyShop.Modules.Identity.Domain.Passkeys;
using AnyShop.Modules.Identity.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Application.Staff.GetStaff;

internal sealed class GetStaffQueryHandler(IReadDb db) : IQueryHandler<GetStaffQuery, IReadOnlyList<StaffResponse>>
{
    public async Task<Result<IReadOnlyList<StaffResponse>>> HandleAsync(GetStaffQuery query, CancellationToken ct)
    {
        var staff = await db.Query<User>().Where(u => u.RoleId != null && !u.IsSample).OrderBy(u => u.Name).ToListAsync(ct);
        var ids = staff.ConvertAll(u => u.Id);
        var withPasskey = await db.Query<Passkey>().Where(p => ids.Contains(p.UserId)).Select(p => p.UserId).Distinct().ToListAsync(ct);
        var withApp = await db.Query<Authenticator>().Where(a => ids.Contains(a.UserId)).Select(a => a.UserId).ToListAsync(ct);
        return staff.ConvertAll(u => StaffResponse.From(u, withPasskey.Contains(u.Id), withApp.Contains(u.Id)));
    }
}
