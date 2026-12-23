using AnyShop.Common.Domain.Results;

namespace AnyShop.Common.Application.Access;

/// <summary>Everyone with an account, for what all work needs, such as the list of products.</summary>
public sealed class SignedInAttribute : AccessAttribute
{
    public override Error? Check(Access access) => null;
}
