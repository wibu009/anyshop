using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using AnyShop.Modules.Orders.Application.Marketplaces;
using AnyShop.Modules.Orders.Infrastructure.Online.Carriers;

namespace AnyShop.Modules.Orders.Infrastructure.Marketplaces;

/// <summary>
/// TikTok Shop Partner API, version 202309. The official documentation could not be opened while this was built (December 2026),
/// so it follows two public clients that agree with each other. See docs/OPERATIONS.md.
/// </summary>
internal sealed class TikTokMarketplace(MarketHttp http, MarketplaceOptions options, TimeProvider clock) : IMarketplace
{
    private const string PageSize = "50";

    public MarketplaceInfo Info { get; } = new(MarketplaceKeys.TikTok, "TikTok Shop",
        "Make an app at partner.tiktokshop.com, under \"App & Service\". Its page shows the app key, the app secret and the service ID. Enter the address of your shop with /admin/ at the end as the redirect URL there.",
        "Service ID, from the authorization link of the app");

    public Uri GetConsentPage(MarketplaceApp app, Uri back, string state) =>
        new(app.Environment == MarketplaceEnvironment.Practice ? options.Practice : options.TikTokConsent, $"/open/authorize?service_id={Uri.EscapeDataString(app.ServiceId ?? "")}&state={Uri.EscapeDataString(state)}");

    public async Task<MarketAnswer<MarketGrant>> OpenAsync(MarketplaceApp app, string code, string? shopNumber, CancellationToken ct)
    {
        var answer = await AskForTokensAsync(app, "get", [("auth_code", code), ("grant_type", "authorized_code")], "", ct);
        if (answer.Value is not { } tokens)
        {
            return answer.As<MarketGrant>();
        }

        var shops = await SendAsync(new MarketplaceAccount(app, tokens), HttpMethod.Get, "/authorization/202309/shops", [], null, ct);
        return shops.Value is null ? shops.As<MarketGrant>()
            : Items(shops.Value["shops"]).FirstOrDefault() is { } shop && shop.Text("cipher") is { } cipher ? new MarketGrant(tokens with { ShopNumber = cipher }, shop.Text("id") ?? cipher, shop.Text("name") ?? Info.Name)
            : MarketAnswer<MarketGrant>.Refused("This account has no shop at TikTok.");
    }

    public Task<MarketAnswer<MarketTokens>> RenewAsync(MarketplaceApp app, MarketTokens tokens, CancellationToken ct) =>
        AskForTokensAsync(app, "refresh", [("refresh_token", tokens.Renewal), ("grant_type", "refresh_token")], tokens.ShopNumber, ct);

    public async Task<MarketAnswer<MarketPage<MarketListing>>> GetListingsAsync(MarketplaceAccount account, string? page, CancellationToken ct)
    {
        var answer = await SendAsync(account, HttpMethod.Post, "/product/202309/products/search", Paged(page), new JsonObject { ["status"] = "ACTIVATE" }, ct);
        return answer.Value is null ? answer.As<MarketPage<MarketListing>>()
            : new MarketPage<MarketListing>([.. Items(answer.Value["products"]).SelectMany(p => Items(p["skus"]).Select(s => new MarketListing(p.Text("id")!, s.Text("id")!, NameOf(p, s), s.Text("seller_sku"), StockOf(s))))], answer.Value.Text("next_page_token"));
    }

    public async Task<MarketAnswer<IReadOnlyDictionary<string, string>>> SendStockAsync(MarketplaceAccount account, string itemId, IReadOnlyDictionary<string, int> stock, CancellationToken ct)
    {
        // Without a warehouse, because most shops have one. TikTok refuses it for a shop with several.
        var answer = await SendAsync(account, HttpMethod.Post, $"/product/202309/products/{itemId}/inventory/update", [], new JsonObject
        {
            ["skus"] = new JsonArray([.. stock.Select(s => new JsonObject { ["id"] = s.Key, ["inventory"] = new JsonArray(new JsonObject { ["quantity"] = s.Value }) })]),
        }, ct);
        return answer.Value is null ? answer.As<IReadOnlyDictionary<string, string>>()
            : Items(answer.Value["errors"]).Where(e => e["detail"].Text("sku_id") is not null).GroupBy(e => e["detail"].Text("sku_id")!).ToDictionary(g => g.Key, g => g.First().Text("message") ?? "TikTok did not take the stock and gave no reason.");
    }

    public async Task<MarketAnswer<MarketPage<string>>> GetChangedOrdersAsync(MarketplaceAccount account, DateTimeOffset from, DateTimeOffset until, string? page, CancellationToken ct)
    {
        var answer = await SendAsync(account, HttpMethod.Post, "/order/202309/orders/search", Paged(page), new JsonObject { ["update_time_ge"] = from.ToUnixTimeSeconds(), ["update_time_lt"] = until.ToUnixTimeSeconds() }, ct);
        return answer.Value is null ? answer.As<MarketPage<string>>() : new MarketPage<string>([.. Items(answer.Value["orders"]).Select(o => o.Text("id")!)], answer.Value.Text("next_page_token"));
    }

    public async Task<MarketAnswer<IReadOnlyList<MarketOrder>>> GetOrdersAsync(MarketplaceAccount account, IReadOnlyCollection<string> numbers, CancellationToken ct)
    {
        var answer = await SendAsync(account, HttpMethod.Get, "/order/202309/orders", [("ids", string.Join(',', numbers))], null, ct);
        return answer.Value is null ? answer.As<IReadOnlyList<MarketOrder>>() : new MarketAnswer<IReadOnlyList<MarketOrder>>([.. Items(answer.Value["orders"]).Select(Read)], null);
    }

    private static MarketOrder Read(JsonNode order)
    {
        var (to, lines) = (order["recipient_address"], Items(order["line_items"]).ToList());
        return new MarketOrder(order.Text("id")!, StageOf(order.Text("status")), DateTimeOffset.FromUnixTimeSeconds((long)(order.Number("create_time") ?? 0)),
            order["payment"].Text("currency") ?? lines.Select(l => l.Text("currency")).FirstOrDefault() ?? "",
            // Every piece is a line there. What TikTok gives on top does not come from the shop, so the shop still gets it.
            [.. lines.Where(l => l.Text("display_status") != "CANCELLED" || order.Text("status") == "CANCELLED").Select(l => (Line: l, Price: (l.Number("sale_price") ?? 0) + (l.Number("platform_discount") ?? 0)))
                .GroupBy(l => (Item: l.Line.Text("product_id")!, Model: l.Line.Text("sku_id")!, l.Price)).Select(g => new MarketLine(g.Key.Item, g.Key.Model, g.First().Line.Text("seller_sku"), g.First().Line.Text("product_name") ?? "", g.Count(), g.Key.Price))],
            to.Text("name"), to.Text("phone_number"), to.Text("full_address"), order.Text("buyer_message"), order.Text("tracking_number") ?? lines.Select(l => l.Text("tracking_number")).FirstOrDefault(c => c is not null), order.Text("cancel_reason"),
            WasSent: order.Number("collection_time") > 0);
    }

    private static MarketStage StageOf(string? status) => status switch
    {
        "AWAITING_SHIPMENT" or "PARTIALLY_SHIPPING" or "AWAITING_COLLECTION" => MarketStage.ToSend,
        "IN_TRANSIT" or "DELIVERED" => MarketStage.OnTheWay,
        "COMPLETED" => MarketStage.Done,
        "CANCELLED" => MarketStage.Cancelled,
        // UNPAID, and ON_HOLD while the customer can still change their mind.
        _ => MarketStage.NotYet,
    };

    /// <summary>Several warehouses together say nothing about the one number that the shop sends.</summary>
    private static int? StockOf(JsonNode sku) => Items(sku["inventory"]).ToList() is [var only] ? (int?)only.Number("quantity") : null;

    private static string NameOf(JsonNode product, JsonNode sku) => string.Join(", ", Items(sku["sales_attributes"]).Select(a => a.Text("value_name")).Prepend(product.Text("title")).OfType<string>());

    private static IReadOnlyList<(string Key, string Value)> Paged(string? page) => page is null ? [("page_size", PageSize)] : [("page_size", PageSize), ("page_token", page)];

    private async Task<MarketAnswer<MarketTokens>> AskForTokensAsync(MarketplaceApp app, string what, IReadOnlyList<(string Key, string Value)> query, string shopNumber, CancellationToken ct)
    {
        var server = app.Environment == MarketplaceEnvironment.Practice ? options.Practice : options.TikTokTokens;
        var answer = Judge(await http.SendAsync(HttpMethod.Get, new Uri(server, $"/api/v2/token/{what}?{Join([("app_key", app.Id), ("app_secret", app.Secret), .. query])}"), null, ct));
        return answer.Value is null ? answer.As<MarketTokens>() with { IsLockedOut = answer.Refusal is not null }
            : answer.Value.Text("access_token") is { } access && answer.Value.Text("refresh_token") is { } renewal
                ? new MarketTokens(access, renewal, shopNumber, DateTimeOffset.FromUnixTimeSeconds((long)(answer.Value.Number("access_token_expire_in") ?? 0))) : MarketAnswer<MarketTokens>.None;
    }

    private async Task<MarketAnswer<JsonObject>> SendAsync(MarketplaceAccount account, HttpMethod method, string path, IReadOnlyList<(string Key, string Value)> query, JsonObject? body, CancellationToken ct)
    {
        var text = body?.ToJsonString();
        var all = new List<(string Key, string Value)>(query) { ("app_key", account.App.Id), ("timestamp", clock.GetUtcNow().ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture)) };
        if (account.Tokens.ShopNumber.Length > 0)
        {
            all.Add(("shop_cipher", account.Tokens.ShopNumber));
        }

        // The secret is at both ends and is the key as well. The values are in the order of their names.
        var secret = account.App.Secret;
        var signed = $"{secret}{path}{string.Concat(all.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + p.Value))}{text}{secret}";
        all.Add(("sign", Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(signed)))));
        var server = account.App.Environment == MarketplaceEnvironment.Practice ? options.Practice : options.TikTok;
        return Judge(await http.SendAsync(method, new Uri(server, $"{path}?{Join(all)}"), text, ct, account.Tokens.Access));
    }

    /// <summary>The code in the body counts, whatever the status of HTTP is.</summary>
    private static MarketAnswer<JsonObject> Judge((int Status, JsonObject Body)? answer)
    {
        if (answer is not { } known || known.Body.Number("code") is not { } code)
        {
            return MarketAnswer<JsonObject>.None;
        }

        return code == 0 ? known.Body["data"] as JsonObject ?? []
            // Codes from 105000 on are about tokens and permissions.
            : MarketAnswer<JsonObject>.Refused(known.Body.Text("message"), known.Status is 401 or 403 || code is >= 105_000 and < 106_000);
    }

    private static string Join(IEnumerable<(string Key, string Value)> query) => string.Join('&', query.Select(p => $"{p.Key}={Uri.EscapeDataString(p.Value)}"));

    private static IEnumerable<JsonNode> Items(JsonNode? list) => (list as JsonArray ?? []).OfType<JsonNode>();
}
