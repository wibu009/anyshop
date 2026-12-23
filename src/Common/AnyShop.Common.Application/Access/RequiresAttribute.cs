using AnyShop.Common.Domain.Results;

namespace AnyShop.Common.Application.Access;

/// <summary>One of these permissions is enough.</summary>
public sealed class RequiresAttribute(params Permission[] anyOf) : AccessAttribute
{
    public override Error? Check(Access access) => anyOf.Any(access.Has) ? null : AccessErrors.NotAllowed;
}
