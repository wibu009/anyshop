using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Storefront.Domain.Media;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Storefront.Application.Media.ChangeMedia;

internal sealed class ChangeMediaCommandHandler(IMediaRepository media, IUnitOfWork unitOfWork) : ICommandHandler<ChangeMediaCommand, MediaResponse>
{
    public async Task<Result<MediaResponse>> HandleAsync(ChangeMediaCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        var description = checks.OptionalText(command.Description, "description", "The description", 200) ?? "";
        if (checks.Error is { } error)
        {
            return error;
        }

        if (await media.FindAsync(command.Id, ct) is not { } file)
        {
            return MediaErrors.NotFound;
        }

        file.Describe(description);
        file.Archive(command.IsArchived);
        await unitOfWork.SaveChangesAsync(ct);
        return MediaResponse.From(file);
    }
}
