using AnyShop.Modules.Storefront.Domain.Media;

namespace AnyShop.Modules.Storefront.Application.Media;

public sealed record MediaResponse(Guid Id, string Description, int Width, int Height, int Size, bool IsArchived, DateTimeOffset CreatedAt)
{
    internal static MediaResponse From(MediaFile m) => new(m.Id, m.Description, m.Width, m.Height, m.Size, m.IsArchived, m.CreatedAt);
}
