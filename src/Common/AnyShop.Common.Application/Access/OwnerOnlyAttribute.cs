using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Common.Application.Access;

/// <summary>Only the owner in person. An AI with the access of an owner is refused.</summary>
public sealed class OwnerOnlyAttribute : AccessAttribute
{
    public override Error? Check(Access access) => access is { IsOwner: true, Actor.IsHuman: true } ? null : AccessErrors.OwnerOnly;
}
