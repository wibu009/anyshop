using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Storefront.Domain.Media;

public static class MediaErrors
{
    public static readonly Error NotFound = Error.NotFound("This picture does not exist.");

    public static readonly Error NotAPicture = Error.InvalidField("file", "This is not a picture that the shop can show. Use JPEG, PNG, WebP or GIF.");
}
