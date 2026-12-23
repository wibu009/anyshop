using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Identity.Application.Security.CancelChangeByLink;

/// <summary>From the link in a message. It works without signing in, because the thief may have locked the owner out.</summary>
[Public]
public sealed record CancelChangeByLinkCommand(string? Token) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => "account-security";

    /// <summary>Never reveals the token, even if someone logs the command.</summary>
    public override string ToString() => nameof(CancelChangeByLinkCommand);
}
