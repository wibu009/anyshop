using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using AnyShop.Modules.Orders.Application.Marketplaces;
using AnyShop.Modules.Orders.Infrastructure.Online.Carriers;

namespace AnyShop.Modules.Orders.Infrastructure.Marketplaces;

/// <summary>
/// Shopee Open Platform, version 2. The official documentation could not be opened while this was built (December 2026), so it
/// follows a public client that is made from it. See docs/OPERATIONS.md.
/// </summary>
internal sealed class ShopeeMarketplace(MarketHttp http, MarketplaceOptions options, TimeProvider clock) : IMarketplace
{
    private const string Root = "/api/v2";
    private const int PageSize = 50;

    /// <summary>Shopee needs one more request for every product with variants, so a page stays short.</summary>
    private const int ProductsAtOnce = 20;

    public MarketplaceInfo Info { get; } = new(MarketplaceKeys.Shopee, "Shopee",
        "Make an app at open.shopee.com, under \"App List\". Its page shows the partner ID and the partner key.", ServiceHelp: null);

    public Uri GetConsentPage(MarketplaceApp app, Uri back, string state) => Sign(app, $"{Root}/shop/auth_partner", [("redirect", back.AbsoluteUri)], tokens: null);

    public async Task<MarketAnswer<MarketGrant>> OpenAsync(MarketplaceApp app, string code, string? shopNumber, CancellationToken ct)
    {
        if (!long.TryParse(shopNumber, NumberStyles.None, CultureInfo.InvariantCulture, out var shop))
        {
            return MarketAnswer<MarketGrant>.Refused("Agree with the account of the shop, and not with a main account of several shops.");
        }

        var answer = await AskForTokensAsync(app, $"{Root}/auth/token/get", new JsonObject { ["code"] = code, ["shop_id"] = shop, ["partner_id"] = PartnerOf(app) }, shopNumber!, ct);
        if (answer.Value is not { } tokens)
        {
            return answer.As<MarketGrant>();
        }

        // Only this answer has its values outside of "response".
        var info = await GetAsync(new MarketplaceAccount(app, tokens), "/shop/get_shop_info", [], ct);
        return info.Value is null ? info.As<MarketGrant>() : new MarketGrant(tokens, shopNumber!, info.Value.Text("shop_name") ?? Info.Name);
    }

    public Task<MarketAnswer<MarketTokens>> RenewAsync(MarketplaceApp app, MarketTokens tokens, CancellationToken ct) =>
        AskForTokensAsync(app, $"{Root}/auth/access_token/get", new JsonObject { ["refresh_token"] = tokens.Renewal, ["shop_id"] = long.Parse(tokens.ShopNumber, CultureInfo.InvariantCulture), ["partner_id"] = PartnerOf(app) }, tokens.ShopNumber, ct);

    public async Task<MarketAnswer<MarketPage<MarketListing>>> GetListingsAsync(MarketplaceAccount account, string? page, CancellationToken ct)
    {
        var list = await GetAsync(account, "/product/get_item_list", [("offset", page ?? "0"), ("page_size", ProductsAtOnce.ToString(CultureInfo.InvariantCulture)), ("item_status", "NORMAL")], ct);
        if (list.Value is null)
        {
            return list.As<MarketPage<MarketListing>>();
        }

        var ids = Items(list.Value["item"]).Select(i => i.Text("item_id")!).ToList();
        var next = list.Value.IsTrue("has_next_page") ? list.Value.Text("next_offset") : null;
        if (ids.Count == 0)
        {
            return new MarketPage<MarketListing>([], next);
        }

        var details = await GetAsync(account, "/product/get_item_base_info", [("item_id_list", string.Join(',', ids))], ct);
        if (details.Value is null)
        {
            return details.As<MarketPage<MarketListing>>();
        }

        var (listings, unread) = (new List<MarketListing>(), new List<string>());
        foreach (var item in Items(details.Value["item_list"]))
        {
            var (id, name) = (item.Text("item_id")!, item.Text("item_name") ?? "");
            if (!item.IsTrue("has_model"))
            {
                listings.Add(new MarketListing(id, "0", name, item.Text("item_sku"), StockOf(item)));
                continue;
            }

            var models = await GetAsync(account, "/product/get_model_list", [("item_id", id)], ct);
            if (models.Value is null && (models.Refusal is null || models.IsLockedOut))
            {
                return models.As<MarketPage<MarketListing>>();
            }

            if (models.Value is null)
            {
                // One product must not hide all others.
                unread.Add(id);
                continue;
            }

            listings.AddRange(Items(models.Value["model"]).Select(m => new MarketListing(id, m.Text("model_id")!, m.Text("model_name") is { } model ? $"{name}, {model}" : name, m.Text("model_sku"), StockOf(m))));
        }

        return new MarketPage<MarketListing>(listings, next, unread);
    }

    /// <summary>What the shop itself offers. Several warehouses together say nothing about the one number that it sends.</summary>
    private static int? StockOf(JsonNode item) => Items(item["stock_info_v2"]?["seller_stock"]).ToList() is [var only] ? (int?)only.Number("stock") : null;

    public async Task<MarketAnswer<IReadOnlyDictionary<string, string>>> SendStockAsync(MarketplaceAccount account, string itemId, IReadOnlyDictionary<string, int> stock, CancellationToken ct)
    {
        var refused = new Dictionary<string, string>();
        foreach (var part in stock.Chunk(PageSize))
        {
            var answer = await SendAsync(account, HttpMethod.Post, "/product/update_stock", [], new JsonObject
            {
                ["item_id"] = long.Parse(itemId, CultureInfo.InvariantCulture),
                ["stock_list"] = new JsonArray([.. part.Select(p => new JsonObject { ["model_id"] = long.Parse(p.Key, CultureInfo.InvariantCulture), ["seller_stock"] = new JsonArray(new JsonObject { ["stock"] = p.Value }) })]),
            }, ct);
            if (answer.Value is null)
            {
                return answer.As<IReadOnlyDictionary<string, string>>();
            }

            foreach (var failure in Items(answer.Value["failure_list"]))
            {
                refused[failure.Text("model_id") ?? "0"] = failure.Text("failed_reason") ?? "Shopee did not take the stock and gave no reason.";
            }
        }

        return refused;
    }

    public async Task<MarketAnswer<MarketPage<string>>> GetChangedOrdersAsync(MarketplaceAccount account, DateTimeOffset from, DateTimeOffset until, string? page, CancellationToken ct)
    {
        var answer = await GetAsync(account, "/order/get_order_list",
            [("time_range_field", "update_time"), ("time_from", Seconds(from)), ("time_to", Seconds(until)), ("page_size", "100"), ("cursor", page ?? "")], ct);
        return answer.Value is null ? answer.As<MarketPage<string>>()
            : new MarketPage<string>([.. Items(answer.Value["order_list"]).Select(o => o.Text("order_sn")!)], answer.Value.IsTrue("more") ? answer.Value.Text("next_cursor") : null);
    }

    public async Task<MarketAnswer<IReadOnlyList<MarketOrder>>> GetOrdersAsync(MarketplaceAccount account, IReadOnlyCollection<string> numbers, CancellationToken ct)
    {
        var answer = await GetAsync(account, "/order/get_order_detail",
            [("order_sn_list", string.Join(',', numbers)), ("response_optional_fields", "item_list,recipient_address,buyer_username,message_to_seller,cancel_reason,buyer_cancel_reason,pickup_done_time")], ct);
        if (answer.Value is null)
        {
            return answer.As<IReadOnlyList<MarketOrder>>();
        }

        var orders = new List<MarketOrder>();
        foreach (var node in Items(answer.Value["order_list"]))
        {
            var order = Read(node);
            if (order.Stage is not (MarketStage.NotYet or MarketStage.Cancelled) && Items(node["item_list"]).Any(IsBundleDeal))
            {
                var prices = await GetAsync(account, "/payment/get_escrow_detail", [("order_sn", order.Number)], ct);
                // The same tokens have just worked, so a clear no is about this question and not about them.
                if (prices is { Value: null, Refusal: null })
                {
                    return prices.As<IReadOnlyList<MarketOrder>>();
                }

                order = WithRealPrices(order, node, prices.Value?["order_income"]?["items"]);
            }

            orders.Add(order);
        }

        return orders;
    }

    /// <summary>"Two for 150,000" has no price of its own for one piece: Shopee says 0, or the price without the deal.</summary>
    private static bool IsBundleDeal(JsonNode item) => item.Text("promotion_type") == "bundle_deal" || Items(item["promotion_list"]).Any(p => p.Text("promotion_type") == "bundle_deal");

    /// <summary>The page about the money says what all pieces of a line cost together.</summary>
    private static MarketOrder WithRealPrices(MarketOrder order, JsonNode node, JsonNode? paid)
    {
        var items = Items(paid).ToList();
        var lines = new List<MarketLine>();
        foreach (var group in Items(node["item_list"]).GroupBy(i => (Item: i.Text("item_id")!, Model: i.Text("model_id") ?? "0")))
        {
            var same = items.Where(i => i.Text("item_id") == group.Key.Item && (i.Text("model_id") ?? "0") == group.Key.Model).ToList();
            var (bought, left) = (group.Sum(i => i.Number("model_quantity_purchased") ?? 0), order.Lines.Where(l => (l.ItemId, l.ModelId) == group.Key).ToList());
            if (same.Count == 0 || bought <= 0 || same.Any(i => i.Number("discounted_price") is null))
            {
                return order with { Unclear = "Shopee does not say what this deal of several products costs. The shop asks again." };
            }

            var pieces = left.Sum(l => l.Quantity);
            lines.Add(left[0] with { Quantity = pieces, Price = 0, Total = same.Sum(i => i.Number("discounted_price")!.Value) * pieces / bought });
        }

        return order with { Lines = lines };
    }

    private static MarketOrder Read(JsonNode order)
    {
        var to = order["recipient_address"];
        return new MarketOrder(order.Text("order_sn")!, StageOf(order.Text("order_status")), DateTimeOffset.FromUnixTimeSeconds((long)(order.Number("create_time") ?? 0)), order.Text("currency") ?? "",
            // What the customer or the shop took out of the order again is not sent any more.
            [.. Items(order["item_list"]).Select(i => new MarketLine(i.Text("item_id")!, i.Text("model_id") ?? "0",
                // The number of the whole product says nothing about one of its variants.
                i.Text("model_sku") ?? (i.Text("model_id") is null or "0" ? i.Text("item_sku") : null), i.Text("item_name") ?? "",
                (int)((i.Number("model_quantity_purchased") ?? 0) - (i.Number("cancelled_qty") ?? 0)), i.Number("model_discounted_price") ?? i.Number("model_original_price") ?? 0))],
            to.Text("name") ?? order.Text("buyer_username"), to.Text("phone"), to.Text("full_address"), order.Text("message_to_seller"), TrackingCode: null, order.Text("cancel_reason") ?? order.Text("buyer_cancel_reason"),
            WasSent: order.Number("pickup_done_time") > 0);
    }

    private static MarketStage StageOf(string? status) => status switch
    {
        "READY_TO_SHIP" or "PROCESSED" or "RETRY_SHIP" => MarketStage.ToSend,
        "SHIPPED" or "TO_CONFIRM_RECEIVE" => MarketStage.OnTheWay,
        "COMPLETED" => MarketStage.Done,
        "CANCELLED" => MarketStage.Cancelled,
        "TO_RETURN" => MarketStage.ComesBack,
        // UNPAID, PENDING, INVOICE_PENDING, and IN_CANCEL while the shop has not answered the customer.
        _ => MarketStage.NotYet,
    };

    private async Task<MarketAnswer<MarketTokens>> AskForTokensAsync(MarketplaceApp app, string path, JsonObject body, string shopNumber, CancellationToken ct)
    {
        var sent = clock.GetUtcNow();
        var answer = Judge(await http.SendAsync(HttpMethod.Post, Sign(app, path, [], tokens: null), body.ToJsonString(), ct));
        if (answer.Value is null)
        {
            // Nothing but another consent helps against a clear no.
            return answer.As<MarketTokens>() with { IsLockedOut = answer.Refusal is not null };
        }

        return answer.Value.Text("access_token") is { } access && answer.Value.Text("refresh_token") is { } renewal
            ? new MarketTokens(access, renewal, shopNumber, sent.AddSeconds((double)(answer.Value.Number("expire_in") ?? 0))) : MarketAnswer<MarketTokens>.None;
    }

    private Task<MarketAnswer<JsonObject>> GetAsync(MarketplaceAccount account, string path, IReadOnlyList<(string Key, string Value)> query, CancellationToken ct) => SendAsync(account, HttpMethod.Get, path, query, null, ct);

    private async Task<MarketAnswer<JsonObject>> SendAsync(MarketplaceAccount account, HttpMethod method, string path, IReadOnlyList<(string Key, string Value)> query, JsonObject? body, CancellationToken ct)
    {
        var answer = Judge(await http.SendAsync(method, Sign(account.App, Root + path, query, account.Tokens), body?.ToJsonString(), ct));
        return answer.Value?["response"] is JsonObject inside ? inside : answer;
    }

    /// <summary>Shopee says what went wrong in the body, whatever the status of HTTP is.</summary>
    private static MarketAnswer<JsonObject> Judge((int Status, JsonObject Body)? answer)
    {
        if (answer is not { } known)
        {
            return MarketAnswer<JsonObject>.None;
        }

        var error = known.Body.Text("error");
        if (error is null)
        {
            return known.Status < 400 ? known.Body : MarketAnswer<JsonObject>.None;
        }

        // Later it may work, so it says nothing about the request.
        return error is "error_server" or "error_inner" or "error_network" or "error_system_busy" or "error_busy" || error.Contains("limit", StringComparison.OrdinalIgnoreCase)
            ? MarketAnswer<JsonObject>.None
            : MarketAnswer<JsonObject>.Refused(known.Body.Text("message") ?? error, known.Status is 401 or 403 || error == "error_auth" || error.Contains("token", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The signature is about the app, the path and the moment, and with tokens also about the shop.</summary>
    private Uri Sign(MarketplaceApp app, string path, IReadOnlyList<(string Key, string Value)> query, MarketTokens? tokens)
    {
        var now = Seconds(clock.GetUtcNow());
        var sign = Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(app.Secret), Encoding.UTF8.GetBytes($"{app.Id}{path}{now}{tokens?.Access}{tokens?.ShopNumber}")));
        var all = new List<(string Key, string Value)>(query) { ("partner_id", app.Id), ("timestamp", now), ("sign", sign) };
        if (tokens is not null)
        {
            all.AddRange([("access_token", tokens.Access), ("shop_id", tokens.ShopNumber)]);
        }

        var server = app.Environment switch { MarketplaceEnvironment.Live => options.ShopeeLive, MarketplaceEnvironment.Sandbox => options.ShopeeSandbox, _ => options.Practice };
        return new Uri(server, $"{path}?{string.Join('&', all.Select(p => $"{p.Key}={Uri.EscapeDataString(p.Value)}"))}");
    }

    private static long PartnerOf(MarketplaceApp app) => long.TryParse(app.Id, NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : 0;

    private static string Seconds(DateTimeOffset time) => time.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);

    private static IEnumerable<JsonNode> Items(JsonNode? list) => (list as JsonArray ?? []).OfType<JsonNode>();
}
