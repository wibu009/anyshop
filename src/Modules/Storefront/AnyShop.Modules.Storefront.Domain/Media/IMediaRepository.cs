namespace AnyShop.Modules.Storefront.Domain.Media;

public interface IMediaRepository
{
    Task<MediaFile?> FindAsync(Guid id, CancellationToken ct);
    Task<MediaFile?> FindByHashAsync(string hash, CancellationToken ct);
    void Add(MediaFile file);
}
