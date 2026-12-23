using AnyShop.Modules.Configuration.Contracts;

namespace AnyShop.Modules.Storefront.Application;

/// <summary>The switch that opens the web shop to the public.</summary>
public static class WebShopFeature
{
    public const string Key = "web-shop";

    public static readonly NumberSetting MaxPieces = new("web-max-pieces", "Web shop", "Most pieces of one product",
        "In one order. It keeps one visitor from reserving the whole stock.", 10, 1, 1000);

    public static readonly NumberSetting PictureSpace = new("picture-space", "Web shop", "Space for pictures",
        "In megabytes. Every backup contains all pictures.", 2000, 10, 100_000);

    internal static readonly FeatureDefinition Definition = new(Key, "Web shop",
        "Customers can look at the products and order them on the internet. While it is off, only people with an account see it.", EnabledByDefault: false);
}
