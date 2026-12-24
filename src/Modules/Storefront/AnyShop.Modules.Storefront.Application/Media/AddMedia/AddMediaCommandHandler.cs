using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Storefront.Application.Media.AddMedia;

internal sealed class AddMediaCommandHandler(MediaSaver saver) : ICommandHandler<AddMediaCommand, MediaResponse>
{
    public Task<Result<MediaResponse>> HandleAsync(AddMediaCommand command, CancellationToken ct) => saver.SaveAsync(command.Bytes, command.Description, isByAi: false, ct);
}
