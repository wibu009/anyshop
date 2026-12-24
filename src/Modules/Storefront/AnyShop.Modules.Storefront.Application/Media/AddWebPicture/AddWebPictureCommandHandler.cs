using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Storefront.Application.Media.AddWebPicture;

internal sealed class AddWebPictureCommandHandler(WebPictures pictures) : ICommandHandler<AddWebPictureCommand, MediaResponse>
{
    public Task<Result<MediaResponse>> HandleAsync(AddWebPictureCommand command, CancellationToken ct) =>
        pictures.AddAsync(command.Address, command.Base64, command.Description, ct);
}
