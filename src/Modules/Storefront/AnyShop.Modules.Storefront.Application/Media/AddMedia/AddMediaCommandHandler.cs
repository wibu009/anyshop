using System.Security.Cryptography;
using AnyShop.Common.Application;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Storefront.Domain.Media;

namespace AnyShop.Modules.Storefront.Application.Media.AddMedia;

internal sealed class AddMediaCommandHandler(IMediaRepository media, ISettings settings, ICurrentActor currentActor, TimeProvider clock)
    : ICommandHandler<AddMediaCommand, MediaResponse>
{
    public async Task<Result<MediaResponse>> HandleAsync(AddMediaCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        var description = checks.OptionalText(command.Description, "description", "The description", 200) ?? "";
        if (checks.Error is { } error)
        {
            return error;
        }

        if (ImageInfo.Read(command.Bytes) is not { } image)
        {
            return MediaErrors.NotAPicture;
        }

        // Sending the same picture again gives the one that is there.
        var hash = Convert.ToHexStringLower(SHA256.HashData(command.Bytes));
        if (await media.FindByHashAsync(hash, ct) is { } existing)
        {
            if (existing.DeletedAt is null)
            {
                existing.Archive(false);
            }
            else
            {
                media.Add(existing.Restore(description, command.Bytes));
            }

            return MediaResponse.From(existing);
        }

        var space = await settings.GetAsync(WebShopFeature.PictureSpace, ct);
        if (await media.GetTotalSizeAsync(ct) + command.Bytes.Length > space * 1_000_000)
        {
            return MediaErrors.NoSpace(space);
        }

        var file = MediaFile.Create(description, image, command.Bytes, hash, currentActor.Get(), clock.GetUtcNow());
        media.Add(file);
        return MediaResponse.From(file);
    }
}
