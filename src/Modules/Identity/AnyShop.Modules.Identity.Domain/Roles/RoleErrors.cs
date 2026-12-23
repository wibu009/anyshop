using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Identity.Domain.Roles;

public static class RoleErrors
{
    public static readonly Error NotFound = Error.NotFound("This role does not exist.");

    public static Error NameTaken(string name) => Error.InvalidField("name", $"There is already a role \"{name}\".");

    public static Error UnknownPermission(string name) => Error.InvalidField("permissions", $"There is no permission \"{name}\".");
}
