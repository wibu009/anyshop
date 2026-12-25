using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Modules.Identity.Domain.Users;

namespace AnyShop.Modules.Identity.Application.Staff.ResetStaffSignIn;

/// <summary>For someone who forgot the password or lost their device. Removes their passkeys and authenticator app, and ends their sessions.</summary>
[OwnerOnly]
[Confirmed]
public sealed record ResetStaffSignInCommand(Guid Id, string? Password) : ICommand<StaffResponse>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"staff:{Id}";

    /// <summary>Never reveals the password, even if someone logs the command.</summary>
    public override string ToString() => nameof(ResetStaffSignInCommand);
}
