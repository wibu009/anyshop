using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Storefront.Domain.Media;

public static class MediaErrors
{
    public static readonly Error NotFound = Error.NotFound("This picture does not exist.");

    public static readonly Error BadAddress = Error.InvalidField("address", "Use the https address of a picture on a public website.");

    public static readonly Error NotReached = Error.InvalidField("address", "The picture could not be loaded from there. Try another one.");

    public static readonly Error TooLarge = Error.InvalidField("address",
        "The picture is larger than 1 MB. Many picture sites have a smaller one, often with a width in the address.");

    public static Error NoSpace(decimal megabytes) => Error.Conflict("no_space",
        $"The pictures of the shop use up their {DecimalText.Format(megabytes)} MB. Delete some, or allow more on the page \"Shop settings\".");

    public static readonly Error NotAPicture = Error.InvalidField("file", "This is not a picture that the shop can show. Use JPEG, PNG, WebP or GIF.");
}
