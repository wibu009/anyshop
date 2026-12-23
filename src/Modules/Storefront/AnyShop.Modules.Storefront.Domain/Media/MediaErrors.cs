using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Storefront.Domain.Media;

public static class MediaErrors
{
    public static readonly Error NotFound = Error.NotFound("This picture does not exist.");

    public static Error NoSpace(decimal megabytes) => Error.Conflict("no_space",
        $"The pictures of the shop use up their {DecimalText.Format(megabytes)} MB. Delete some, or allow more on the page \"Shop settings\".");

    public static readonly Error NotAPicture = Error.InvalidField("file", "This is not a picture that the shop can show. Use JPEG, PNG, WebP or GIF.");
}
