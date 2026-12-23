using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Identity.Domain.Users;

public static class UserErrors
{
    /// <summary>One message for every reason, so it does not reveal which emails exist.</summary>
    public static readonly Error SignInFailed = Error.Invalid("sign_in_failed", "The email or password is wrong.");
}
