using System.Text.Json.Nodes;
using AnyShop.Common.Domain;

namespace AnyShop.Modules.Storefront.Application.Front;

/// <summary>What every page of the web shop needs.</summary>
/// <param name="IsOpen">False while only people with an account see the web shop.</param>
/// <param name="IsOnlyForOrders">The web shop is closed, and this is only the frame around an order.</param>
/// <param name="EventEndsAt">The end of the event that people see now, for a countdown.</param>
/// <param name="HasSale">Whether the event makes something cheaper.</param>
/// <param name="ChangesAt">When the shop looks different the next time, so an open page can load it.</param>
/// <param name="LogoText">What the logo shows, for people who cannot see it.</param>
public sealed record FrontResponse(
    string Name, string Currency, int CurrencyDecimals, string NumberFormat, string CurrencyDisplay, bool IsOpen, JsonObject Theme, string? LogoText,
    IReadOnlyList<FrontPageLink> Pages, DateTimeOffset? EventEndsAt, bool HasSale, DateTimeOffset? ChangesAt, bool IsOnlyForOrders = false, bool HasAccounts = false);

public sealed record FrontPageLink(string Key, string Title, bool InMenu, bool InFooter, decimal Position);

public sealed record FrontPageResponse(string Key, JsonObject Page, IReadOnlyList<FrontImage> Images);

public sealed record FrontImage(Guid Id, string Description, int Width, int Height);
