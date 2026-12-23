using AnyShop.Common.Domain.Results;

namespace AnyShop.Common.Application.Access;

/// <summary>Works without signing in.</summary>
public sealed class PublicAttribute : AccessAttribute
{
    public override Error? Check(Access access) => null;
}
