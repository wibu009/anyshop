using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Storefront.Domain.Media;

namespace AnyShop.Modules.Storefront.Application.Media;

/// <summary>Adds a picture that an AI found on the web or made itself.</summary>
internal sealed class WebPictures(IPictureDownload download, MediaSaver saver, IUnitOfWork unitOfWork)
{
    public async Task<Result<MediaResponse>> AddAsync(string? address, string? base64, string? description, CancellationToken ct)
    {
        if ((address is null) == (base64 is null))
        {
            return Error.InvalidField("address", "Give either the address of the picture or its content.");
        }

        byte[] bytes;
        if (base64 is not null)
        {
            var buffer = new byte[base64.Length];
            if (!Convert.TryFromBase64String(base64, buffer, out var length))
            {
                return Error.InvalidField("base64", "The content is not Base64.");
            }

            bytes = buffer[..length];
        }
        else if (!Uri.TryCreate(address, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps || uri.UserInfo.Length > 0)
        {
            return MediaErrors.BadAddress;
        }
        else
        {
            // Before the transaction, because the other server can be slow.
            var got = await download.GetAsync(uri, ct);
            if (!got.IsSuccess)
            {
                return got.Error;
            }

            bytes = got.Value;
        }

        return await unitOfWork.InTransactionAsync(MediaSaver.LockKey, () => saver.SaveAsync(bytes, description, isByAi: true, ct), ct);
    }
}
