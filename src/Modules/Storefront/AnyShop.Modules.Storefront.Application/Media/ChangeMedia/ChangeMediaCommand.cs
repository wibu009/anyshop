using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Storefront.Application.Media.ChangeMedia;

[Requires(Permission.ManageProducts, Permission.PrepareConfiguration)]
public sealed record ChangeMediaCommand(Guid Id, string? Description, bool IsArchived) : ICommand<MediaResponse>;
