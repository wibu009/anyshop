using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Modules.Configuration.Contracts;

namespace AnyShop.Modules.Storefront.Application.Wishes.AskAi;

/// <summary>Asks an AI to change a draft. It works on it as soon as it has time.</summary>
/// <param name="DesignerId">The AI employee that should do it. Without one, the first that is free.</param>
[Requires(Permission.PrepareConfiguration)]
public sealed record AskAiCommand(Guid DraftId, Guid Id, string? Text, string? Page, Guid? DesignerId) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => IDraftEditor.LockKey;
}

[Requires(Permission.PrepareConfiguration)]
public sealed record CancelWishCommand(Guid Id) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => IDraftEditor.LockKey;
}
