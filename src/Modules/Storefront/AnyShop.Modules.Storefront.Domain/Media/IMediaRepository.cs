namespace AnyShop.Modules.Storefront.Domain.Media;

public interface IMediaRepository
{
    Task<MediaFile?> FindAsync(Guid id, CancellationToken ct);
    Task<MediaFile?> FindByHashAsync(string hash, CancellationToken ct);
    Task<int> CountSinceAsync(Guid actorId, DateTimeOffset since, CancellationToken ct);
    Task<long> GetTotalSizeAsync(CancellationToken ct);
    Task DeleteContentAsync(Guid id, CancellationToken ct);
    void Add(MediaFile file);
    void Add(MediaContent content);
}
