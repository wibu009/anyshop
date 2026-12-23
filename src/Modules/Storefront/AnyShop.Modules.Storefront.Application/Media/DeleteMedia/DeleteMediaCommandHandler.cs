using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Storefront.Domain.Media;

namespace AnyShop.Modules.Storefront.Application.Media.DeleteMedia;

internal sealed class DeleteMediaCommandHandler(IMediaRepository media, IAuditLog audit, TimeProvider clock)
    : ICommandHandler<DeleteMediaCommand, MediaResponse>
{
    public async Task<Result<MediaResponse>> HandleAsync(DeleteMediaCommand command, CancellationToken ct)
    {
        if (await media.FindAsync(command.Id, ct) is not { } file)
        {
            return MediaErrors.NotFound;
        }

        file.Delete(clock.GetUtcNow());
        await media.DeleteContentAsync(file.Id, ct);
        audit.Record(new AuditEvent("media.deleted", "Media", file.Id.ToString(), "Deleted a picture for good"));
        return MediaResponse.From(file);
    }
}
