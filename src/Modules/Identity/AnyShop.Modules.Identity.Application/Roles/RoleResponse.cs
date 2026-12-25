using AnyShop.Modules.Identity.Domain.Roles;

namespace AnyShop.Modules.Identity.Application.Roles;

public sealed record RoleResponse(Guid Id, string Name, IReadOnlyList<string> Permissions, decimal MaxDiscountPercent, decimal? MaxRefund, bool NeedsSecondStep)
{
    internal static RoleResponse From(Role r) => new(r.Id, r.Name, r.Permissions, r.MaxDiscountPercent, r.MaxRefund, r.NeedsSecondStep);
}
