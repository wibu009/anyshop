using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;

namespace AnyShop.Modules.Configuration.Application.Shop.GetShop;

[SignedIn]
public sealed record GetShopQuery : IQuery<ShopResponse>;

/// <summary>What every page needs to show amounts and times the way this shop writes them.</summary>
/// <param name="TimeZone">The clock of the shop, which can be another one than that of the computer.</param>
/// <param name="CurrencyDecimals">The decimal places of the smallest unit: 0 for VND, 2 for USD.</param>
/// <param name="HasRepairs">Also after the shop stopped taking them, as long as it still has something of a customer, or has sold something with a warranty.</param>
/// <param name="TakesGiftCards">Also after the shop stopped selling them, as long as customers have money on one.</param>
public sealed record ShopResponse(string Name, string Currency, int CurrencyDecimals, string NumberFormat, string CurrencyDisplay, string TimeZone, bool UsesMakingList, bool UsesTableCodes, bool SellsGiftCards, bool TakesGiftCards, bool TakesRepairs, bool HasRepairs, bool UsesAccounts, bool UsesReviews);
