using System.Collections.ObjectModel;
using System.Text.Json.Nodes;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Storefront.Application.Design;
using AnyShop.Modules.Storefront.Domain.Design;
using AnyShop.Modules.Storefront.Domain.Media;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Storefront.Application.Front;

/// <summary>Turns the theme and the pages of a configuration into what the web shop shows.</summary>
internal sealed class FrontReader(ISettings settings, IReadDb db, Currency currency)
{
    public async Task<FrontResponse> ReadAsync(
        IReadOnlyDictionary<string, JsonObject> themes, IReadOnlyDictionary<string, JsonObject> pages, bool isOpen, CancellationToken ct)
    {
        // What is published passed the checks. A draft may be broken; then its broken parts do not show up.
        var good = pages.Where(p => !PageDefinition.Check(p.Key, p.Value).Any()).ToDictionary(p => p.Key, p => PageDefinition.Complete(p.Value));
        var theme = ThemeSection.Complete(themes.GetValueOrDefault(ThemeSection.SectionName)) ?? ThemeSection.Complete(null)!;
        var links = good.Select(p => new FrontPageLink(p.Key, p.Value["title"]!.ToString(), p.Value["inMenu"]!.GetValue<bool>(),
                p.Value["inFooter"]!.GetValue<bool>(), p.Value["position"]!.GetValue<decimal>()))
            .OrderBy(p => p.Position).ThenBy(p => p.Title, StringComparer.Ordinal).ToList();
        var logo = Guid.TryParse(theme["logo"]!.ToString(), out var id) ? id : (Guid?)null;
        var logoText = logo is null ? null : await db.Query<MediaFile>().Where(m => m.Id == logo).Select(m => m.Description).SingleOrDefaultAsync(ct);
        return new FrontResponse(await settings.GetAsync(ShopFormat.Name, ct), currency.Code, currency.Decimals, await settings.GetAsync(ShopFormat.NumberFormat, ct),
            await settings.GetAsync(ShopFormat.CurrencyDisplay, ct), isOpen, theme, logoText, links);
    }

    /// <summary>A page with what its pictures show, for people who cannot see them.</summary>
    public async Task<FrontPageResponse> ReadPageAsync(string key, JsonObject page, CancellationToken ct)
    {
        var ids = PageDefinition.Images(page).Distinct().ToList();
        var images = await db.Query<MediaFile>().Where(m => ids.Contains(m.Id)).Select(m => new FrontImage(m.Id, m.Description, m.Width, m.Height)).ToListAsync(ct);
        return new FrontPageResponse(key, PageDefinition.Complete(page), images);
    }
}
