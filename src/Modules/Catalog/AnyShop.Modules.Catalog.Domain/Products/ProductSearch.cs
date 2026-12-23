using System.Text.Json;
using System.Text.Json.Nodes;
using AnyShop.Common.Domain;

namespace AnyShop.Modules.Catalog.Domain.Products;

/// <summary>What the web shop finds a product by. Accents and capital letters do not matter: "ao" finds "Áo".</summary>
public static class ProductSearch
{
    /// <summary>The words of a text in one plain form.</summary>
    public static string Plain(string text) =>
        string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Select(PlainLetters.ToCode).Where(w => w.Length > 0));

    /// <summary>Everything a customer might type. The SKU is not in it, because it is the shop's own.</summary>
    public static string TextOf(Product product) => Plain(string.Join(' ',
        [product.Name, product.Type.Name, .. product.Attributes.Select(a => a.Value).OfType<JsonValue>().Where(v => v.GetValueKind() == JsonValueKind.String).Select(v => v.GetValue<string>()),
            .. product.Variants.SelectMany(v => v.OptionValues.Values).Distinct()]));

    /// <summary>What a customer can filter by, such as <c>a:cover=Hard</c> for an attribute or <c>o:size=M</c> for an option.</summary>
    public static IReadOnlyList<string> FacetsOf(Product product) =>
    [
        .. product.Attributes.Where(a => a.Value is not null).Select(a => $"a:{a.Key}={a.Value}"),
        .. product.Variants.Where(v => !v.IsArchived).SelectMany(v => v.OptionValues.Select(o => $"o:{o.Key}={o.Value}")).Distinct(),
    ];

    /// <summary>The readable part of an address, such as <c>dune-messiah</c>.</summary>
    public static string SlugOf(string name)
    {
        var slug = Plain(name.Replace('-', ' ').Replace('/', ' ')).ToLowerInvariant().Replace(' ', '-');
        return slug.Length == 0 ? "product" : slug[..Math.Min(slug.Length, 80)].Trim('-');
    }
}
