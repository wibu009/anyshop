using System.Security.Cryptography;
using AnyShop.Common.Application;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Storefront.Domain.Media;

namespace AnyShop.Modules.Storefront.Application.Media;

/// <summary>Puts a picture into the library, wherever it came from. Must run in a transaction with <see cref="LockKey"/>.</summary>
internal sealed class MediaSaver(IMediaRepository media, ISettings settings, ICurrentActor currentActor, TimeProvider clock)
{
    public const string LockKey = "media";

    public async Task<Result<MediaResponse>> SaveAsync(byte[] bytes, string? about, CancellationToken ct)
    {
        var checks = new InputChecks();
        var description = checks.OptionalText(about, "description", "The description", 200) ?? "";
        if (checks.Error is { } error)
        {
            return error;
        }

        if (ImageInfo.Read(bytes) is not { } image)
        {
            return MediaErrors.NotAPicture;
        }

        // Sending the same picture again gives the one that is there.
        var hash = Convert.ToHexStringLower(SHA256.HashData(bytes));
        if (await media.FindByHashAsync(hash, ct) is { } existing)
        {
            if (existing.DeletedAt is null)
            {
                existing.Archive(false);
            }
            else
            {
                media.Add(existing.Restore(description, bytes));
            }

            return MediaResponse.From(existing);
        }

        var space = await settings.GetAsync(WebShopFeature.PictureSpace, ct);
        if (await media.GetTotalSizeAsync(ct) + bytes.Length > space * 1_000_000)
        {
            return MediaErrors.NoSpace(space);
        }

        var file = MediaFile.Create(description, image, bytes, hash, currentActor.Get(), clock.GetUtcNow());
        media.Add(file);
        return MediaResponse.From(file);
    }
}
