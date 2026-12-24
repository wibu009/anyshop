using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Storefront.Application.Media.AddMedia;

/// <summary>Adds a picture to the library. The browser makes large pictures smaller before it sends them.</summary>
[Requires(Permission.ManageProducts, Permission.PrepareConfiguration)]
public sealed record AddMediaCommand(byte[] Bytes, string? Description) : ICommand<MediaResponse>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => MediaSaver.LockKey;
}
