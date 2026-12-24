using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Storefront.Application.Media.AddWebPicture;

/// <summary>Adds a picture from a public address, or one that an AI made and sends as Base64.</summary>
[Requires(Permission.ManageProducts, Permission.PrepareConfiguration)]
public sealed record AddWebPictureCommand(string? Address, string? Base64, string? Description) : ICommand<MediaResponse>;
