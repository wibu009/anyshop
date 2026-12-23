using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Storefront.Application.Media.DeleteMedia;

/// <summary>
/// Deletes the content of a picture for good, for example a photo of a person who did not agree. Hiding is enough for
/// everything else, because pages that still use the picture then keep it.
/// </summary>
[OwnerOnly]
public sealed record DeleteMediaCommand(Guid Id) : ICommand<MediaResponse>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => "media";
}
