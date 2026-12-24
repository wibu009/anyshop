using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Storefront.Application.Media;

/// <summary>Gets a picture from a public address. It never reaches the network of the server.</summary>
public interface IPictureDownload
{
    Task<Result<byte[]>> GetAsync(Uri address, CancellationToken ct);
}
