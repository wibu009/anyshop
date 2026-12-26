using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace AnyShop.CarrierSimulator;

/// <summary>Answers like Shopee Open Platform (version 2) and the TikTok Shop Partner API (version 202309), as far as the shop uses them.</summary>
internal static class MarketApi
{
    private const string ShopeeShop = "220011";
    private const string Cipher = "practice-cipher";

    public static void Map(WebApplication app)
    {
        MapShopee(app);
        MapTikTok(app);
        MapPages(app);
    }

    private static void MapShopee(WebApplication app)
    {
        var api = app.MapGroup("/api/v2");
        api.MapGet("/shop/auth_partner", (HttpContext context, SimulatedMarkets all, string redirect) =>
            IsShopee(context, all.Shopee, needsToken: false) ? Results.Redirect($"{redirect}{(redirect.Contains('?') ? '&' : '?')}code={all.Shopee.Code}&shop_id={ShopeeShop}") : ShopeeError("error_sign", "Wrong sign."));
        api.MapPost("/auth/token/get", async (HttpContext context, SimulatedMarkets all) =>
        {
            var body = await ReadAsync(context);
            return !IsShopee(context, all.Shopee, needsToken: false) || body["partner_id"]!.ToJsonString() != SimulatedMarket.AppId ? ShopeeError("error_sign", "Wrong sign.")
                : (string?)body["code"] != all.Shopee.Code || body["shop_id"]!.ToJsonString() != ShopeeShop ? ShopeeError("invalid_code", "Invalid code, please check.") : ShopeeTokens(all.Shopee);
        });
        api.MapPost("/auth/access_token/get", async (HttpContext context, SimulatedMarkets all) =>
            all.Shopee.IsAway ? Results.StatusCode(502)
            : all.Shopee.HasNoConsent || !IsShopee(context, all.Shopee, needsToken: false) || (string?)(await ReadAsync(context))["refresh_token"] != all.Shopee.Renewal ? ShopeeError("error_auth", "Your refresh_token is invalid.") : ShopeeTokens(all.Shopee));

        // Everything else needs a token.
        Get("/shop/get_shop_info", (_, market) => new JsonObject { ["error"] = "", ["message"] = "", ["shop_name"] = market.ShopName, ["region"] = "VN" });
        Get("/product/get_item_list", (query, market) =>
        {
            var ids = market.Listings.Values.Select(l => l.ItemId).Distinct().Order(StringComparer.Ordinal).ToList();
            var (offset, size) = (int.Parse(query["offset"]!, CultureInfo.InvariantCulture), int.Parse(query["page_size"]!, CultureInfo.InvariantCulture));
            return Shopee(new JsonObject
            {
                ["item"] = Array(ids.Skip(offset).Take(size), id => new JsonObject { ["item_id"] = long.Parse(id, CultureInfo.InvariantCulture), ["item_status"] = "NORMAL" }), ["total_count"] = ids.Count,
                ["has_next_page"] = offset + size < ids.Count, ["next_offset"] = offset + size,
            });
        });
        Get("/product/get_item_base_info", (query, market) => Shopee(new JsonObject
        {
            ["item_list"] = Array(query["item_id_list"].ToString().Split(','), id =>
            {
                var models = market.Listings.Values.Where(l => l.ItemId == id).ToList();
                return new JsonObject { ["item_id"] = long.Parse(id, CultureInfo.InvariantCulture), ["item_name"] = models[0].Title, ["item_sku"] = models[0].ModelId == "0" ? models[0].Sku : "", ["has_model"] = models[0].ModelId != "0", ["stock_info_v2"] = Stock(models[0]) };
            }),
        }));
        Get("/product/get_model_list", (query, market) => Shopee(new JsonObject
        {
            ["model"] = Array(market.Listings.Values.Where(l => l.ItemId == query["item_id"]), l => new JsonObject { ["model_id"] = long.Parse(l.ModelId, CultureInfo.InvariantCulture), ["model_name"] = l.Title, ["model_sku"] = l.Sku, ["stock_info_v2"] = Stock(l) }),
        }), "item_id");
        Get("/payment/get_escrow_detail", (query, market) => Shopee(new JsonObject
        {
            ["order_sn"] = query["order_sn"].ToString(),
            ["order_income"] = new JsonObject
            {
                ["items"] = Array(market.Orders[query["order_sn"]!].Lines, l => new JsonObject
                {
                    ["item_id"] = long.Parse(l.Listing.ItemId, CultureInfo.InvariantCulture), ["model_id"] = long.Parse(l.Listing.ModelId, CultureInfo.InvariantCulture),
                    ["quantity_purchased"] = l.Quantity, ["discounted_price"] = l.DealTotal ?? (l.Price * l.Quantity), ["activity_type"] = l.DealTotal is null ? "" : "bundle_deal",
                }),
            },
        }));
        Get("/order/get_order_list", (query, market) =>
        {
            var (from, until) = (long.Parse(query["time_from"]!, CultureInfo.InvariantCulture), long.Parse(query["time_to"]!, CultureInfo.InvariantCulture));
            return until - from > 15 * 86400 ? new JsonObject { ["error"] = "order.order_list_invalid_time", ["message"] = "Start time must be earlier than end time and diff in 15days." }
                : Shopee(new JsonObject { ["more"] = false, ["next_cursor"] = "", ["order_list"] = Array(Changed(market, from, until), o => new JsonObject { ["order_sn"] = o.Number }) });
        });
        Get("/order/get_order_detail", (query, market) => Shopee(new JsonObject
        {
            ["order_list"] = Array(query["order_sn_list"].ToString().Split(',').Select(n => market.Orders.GetValueOrDefault(n)).OfType<SimulatedMarketOrder>(), o => new JsonObject
            {
                ["order_sn"] = o.Number, ["region"] = "VN", ["currency"] = o.Currency, ["order_status"] = o.Status, ["create_time"] = o.CreatedAt.ToUnixTimeSeconds(), ["update_time"] = o.UpdatedAt.ToUnixTimeSeconds(),
                ["message_to_seller"] = o.Note, ["cancel_reason"] = o.CancelReason ?? "", ["pickup_done_time"] = o.CollectedAt?.ToUnixTimeSeconds() ?? 0,
                ["recipient_address"] = new JsonObject { ["name"] = "H****a", ["phone"] = "******17", ["full_address"] = "****** Phường Sài Gòn, Hồ Chí Minh" },
                ["item_list"] = Array(o.Lines, l => new JsonObject
                {
                    ["item_id"] = long.Parse(l.Listing.ItemId, CultureInfo.InvariantCulture), ["item_name"] = l.Listing.Title, ["item_sku"] = l.Listing.ModelId == "0" ? l.Listing.Sku : "",
                    ["model_id"] = long.Parse(l.Listing.ModelId, CultureInfo.InvariantCulture), ["model_sku"] = l.Listing.ModelId == "0" ? "" : l.Listing.Sku, ["model_quantity_purchased"] = l.Quantity,
                    ["cancelled_qty"] = l == o.Lines[0] ? o.TakenBack : 0, ["promotion_type"] = l.DealTotal is null ? "" : "bundle_deal",
                    // As a number with a decimal place, which is how it comes.
                    ["model_original_price"] = l.Listing.Price, ["model_discounted_price"] = JsonNode.Parse($"{(l.DealTotal is null ? l.Price : 0).ToString(CultureInfo.InvariantCulture)}.0"),
                }),
            }),
        }), "order_sn_list");
        api.MapPost("/product/update_stock", async (HttpContext context, SimulatedMarkets all) =>
        {
            if (Refuse(context, all.Shopee, IsShopee(context, all.Shopee, needsToken: true)) is { } no)
            {
                return no;
            }

            var body = await ReadAsync(context);
            var failures = new JsonArray();
            foreach (var one in (JsonArray)body["stock_list"]!)
            {
                var model = one!["model_id"]!.ToJsonString();
                if (model == all.Shopee.RefusedModel || !all.Shopee.Listings.TryGetValue((body["item_id"]!.ToJsonString(), model), out var listing))
                {
                    failures.Add(new JsonObject { ["model_id"] = one["model_id"]!.DeepClone(), ["failed_reason"] = "The stock is locked by a promotion." });
                    continue;
                }

                listing.Stock = (int)one["seller_stock"]![0]!["stock"]!;
            }

            return Results.Json(Shopee(new JsonObject { ["failure_list"] = failures }));
        });

        void Get(string path, Func<IQueryCollection, SimulatedMarket, JsonObject> answer, string? numbers = null) => api.MapGet(path, (HttpContext context, SimulatedMarkets all) =>
            Refuse(context, all.Shopee, IsShopee(context, all.Shopee, needsToken: true))
            ?? (numbers is not null && all.Shopee.BrokenNumber is { } broken && context.Request.Query[numbers].ToString().Split(',').Contains(broken) ? ShopeeError("error_param", "Wrong parameters, detail: this one is broken.")
                : Results.Json(answer(context.Request.Query, all.Shopee))));

        static JsonObject Stock(SimulatedListing listing) => new() { ["seller_stock"] = new JsonArray(new JsonObject { ["location_id"] = "", ["stock"] = listing.Stock }) };

        static IResult? Refuse(HttpContext context, SimulatedMarket market, bool isRight)
        {
            market.Requests.Enqueue(context.Request.Path);
            market.OnRequest?.Invoke();
            return market.IsAway ? Results.StatusCode(502)
                : market.ForbiddenPath is { } no && context.Request.Path.Value!.Contains(no, StringComparison.Ordinal) ? ShopeeError("error_permission", "No permission to current api.", 403)
                : isRight ? null : ShopeeError("invalid_acceess_token", "Invalid access_token, please have a check.", 403);
        }
    }

    /// <summary>Written from the documentation, and not with the code of the shop, so both would have to make the same mistake.</summary>
    private static bool IsShopee(HttpContext context, SimulatedMarket market, bool needsToken)
    {
        var query = context.Request.Query;
        var text = $"{query["partner_id"]}{context.Request.Path}{query["timestamp"]}{(needsToken ? $"{query["access_token"]}{query["shop_id"]}" : "")}";
        return Hmac(market.AppSecret, text) == query["sign"] && query["partner_id"] == SimulatedMarket.AppId && (!needsToken || (query["access_token"] == market.Access && market.Access.Length > 0 && query["shop_id"] == ShopeeShop));
    }

    private static IResult ShopeeTokens(SimulatedMarket market)
    {
        var (access, renewal) = market.Grant();
        return Results.Json(new JsonObject { ["error"] = "", ["message"] = "", ["access_token"] = access, ["refresh_token"] = renewal, ["expire_in"] = (int)market.Lifetime.TotalSeconds, ["request_id"] = "1" });
    }

    private static JsonObject Shopee(JsonObject response) => new() { ["error"] = "", ["message"] = "", ["request_id"] = "1", ["response"] = response };

    private static IResult ShopeeError(string error, string message, int status = 200) => Results.Json(new JsonObject { ["error"] = error, ["message"] = message, ["request_id"] = "1" }, statusCode: status);

    private static void MapTikTok(WebApplication app)
    {
        // The page is on another server in reality, and goes back to the address that the app has there.
        app.MapGet("/open/authorize", (HttpContext context, SimulatedMarkets all, string service_id, string state) => service_id != SimulatedMarket.ServiceId ? Results.BadRequest()
            : Results.Redirect($"{Environment.GetEnvironmentVariable("SIMULATOR_SHOP") ?? "http://localhost:5173/admin/"}?app_key={SimulatedMarket.AppId}&code={all.TikTok.Code}&locale=vi&shop_region=VN&state={state}"));
        app.MapGet("/api/v2/token/get", (HttpContext context, SimulatedMarkets all) =>
            !IsApp(context, all.TikTok) || context.Request.Query["auth_code"] != all.TikTok.Code || context.Request.Query["grant_type"] != "authorized_code" ? TikTokError(36004004, "Authorization code is invalid.") : TikTokTokens(all.TikTok));
        app.MapGet("/api/v2/token/refresh", (HttpContext context, SimulatedMarkets all) =>
            all.TikTok.IsAway ? Results.StatusCode(502)
            : all.TikTok.HasNoConsent || !IsApp(context, all.TikTok) || context.Request.Query["refresh_token"] != all.TikTok.Renewal || context.Request.Query["grant_type"] != "refresh_token" ? TikTokError(36004009, "Refresh token is invalid.") : TikTokTokens(all.TikTok));

        app.MapGet("/authorization/202309/shops", (HttpContext context, SimulatedMarkets all) => AnswerAsync(context, all.TikTok, _ => new JsonObject { ["shops"] = new JsonArray(new JsonObject { ["id"] = "7001", ["name"] = all.TikTok.ShopName, ["region"] = "VN", ["cipher"] = Cipher }) }, needsShop: false));
        app.MapPost("/product/202309/products/search", (HttpContext context, SimulatedMarkets all) => AnswerAsync(context, all.TikTok, _ => new JsonObject
        {
            ["products"] = Array(all.TikTok.Listings.Values.GroupBy(l => l.ItemId), g => new JsonObject { ["id"] = g.Key, ["title"] = g.First().Title, ["status"] = "ACTIVATE", ["skus"] = Array(g, l => new JsonObject { ["id"] = l.ModelId, ["seller_sku"] = l.Sku ?? "", ["inventory"] = new JsonArray(new JsonObject { ["warehouse_id"] = "1", ["quantity"] = l.Stock }) }) }),
            ["next_page_token"] = "",
        }));
        app.MapPost("/order/202309/orders/search", (HttpContext context, SimulatedMarkets all) => AnswerAsync(context, all.TikTok, body => new JsonObject
        {
            ["orders"] = Array(Changed(all.TikTok, (long)body["update_time_ge"]!, (long)body["update_time_lt"]!), o => new JsonObject { ["id"] = o.Number }), ["next_page_token"] = "",
        }));
        app.MapGet("/order/202309/orders", (HttpContext context, SimulatedMarkets all) => AnswerAsync(context, all.TikTok, _ => new JsonObject
        {
            ["orders"] = Array(context.Request.Query["ids"].ToString().Split(',').Select(n => all.TikTok.Orders.GetValueOrDefault(n)).OfType<SimulatedMarketOrder>(), o => new JsonObject
            {
                ["id"] = o.Number, ["status"] = o.Status, ["create_time"] = o.CreatedAt.ToUnixTimeSeconds(), ["update_time"] = o.UpdatedAt.ToUnixTimeSeconds(), ["buyer_message"] = "", ["collection_time"] = o.CollectedAt?.ToUnixTimeSeconds() ?? 0, ["cancel_reason"] = o.CancelReason ?? "",
                ["tracking_number"] = o.Status == all.TikTok.Stages[0] ? "" : "TT123", ["payment"] = new JsonObject { ["currency"] = o.Currency },
                ["recipient_address"] = new JsonObject { ["name"] = "H*** N***", ["phone_number"] = "(+84)91*****17", ["full_address"] = "Vietnam, Hồ Chí Minh, Phường Sài Gòn, ***" },
                // Every piece is a line of its own there.
                ["line_items"] = Array(o.Lines.SelectMany(l => Enumerable.Repeat(l, l.Quantity)).Select((l, i) => (Line: l, IsTakenBack: i < o.TakenBack)), x =>
                {
                    var (l, isTakenBack) = x;
                    return new JsonObject
                {
                    ["id"] = Guid.NewGuid().ToString("N"), ["product_id"] = l.Listing.ItemId, ["sku_id"] = l.Listing.ModelId, ["seller_sku"] = l.Listing.Sku ?? "", ["product_name"] = l.Listing.Title, ["currency"] = o.Currency,
                    ["sale_price"] = (l.Price - l.PlatformDiscount).ToString(CultureInfo.InvariantCulture), ["platform_discount"] = l.PlatformDiscount.ToString(CultureInfo.InvariantCulture), ["display_status"] = isTakenBack ? "CANCELLED" : o.Status,
                    };
                }),
            }),
        }));
        app.MapPost("/product/202309/products/{id}/inventory/update", (string id, HttpContext context, SimulatedMarkets all) => AnswerAsync(context, all.TikTok, body =>
        {
            var errors = new JsonArray();
            foreach (var sku in (JsonArray)body["skus"]!)
            {
                var model = (string)sku!["id"]!;
                if (model == all.TikTok.RefusedModel || !all.TikTok.Listings.TryGetValue((id, model), out var listing))
                {
                    errors.Add(new JsonObject { ["code"] = 12052048, ["message"] = "The stock is locked by a promotion.", ["detail"] = new JsonObject { ["sku_id"] = model } });
                    continue;
                }

                listing.Stock = (int)sku["inventory"]![0]!["quantity"]!;
            }

            return new JsonObject { ["errors"] = errors };
        }));

        static bool IsApp(HttpContext context, SimulatedMarket market) => context.Request.Query["app_key"] == SimulatedMarket.AppId && context.Request.Query["app_secret"] == market.AppSecret;
    }

    private static async Task<IResult> AnswerAsync(HttpContext context, SimulatedMarket market, Func<JsonObject, JsonObject> answer, bool needsShop = true)
    {
        market.Requests.Enqueue(context.Request.Path);
        market.OnRequest?.Invoke();
        if (market.IsAway)
        {
            return Results.StatusCode(502);
        }

        if (market.ForbiddenPath is { } no && context.Request.Path.Value!.Contains(no, StringComparison.Ordinal))
        {
            return TikTokError(105005, "Access denied, please check the scope of the app.");
        }

        using var reader = new StreamReader(context.Request.Body);
        var (text, query) = (await reader.ReadToEndAsync(), context.Request.Query);
        var names = query.Keys.Where(k => k is not ("sign" or "access_token")).ToList();
        names.Sort(string.CompareOrdinal);
        var signed = market.AppSecret + context.Request.Path + string.Join("", names.Select(n => n + query[n])) + text + market.AppSecret;
        return Hmac(market.AppSecret, signed) != query["sign"] ? TikTokError(106001, "Invalid signature.")
            : market.Access.Length == 0 || context.Request.Headers["x-tts-access-token"] != market.Access ? TikTokError(105002, "Expired credentials: 'access_token'.")
            : needsShop && query["shop_cipher"] != Cipher ? TikTokError(106011, "Invalid shop_cipher.")
            : Results.Json(new JsonObject { ["code"] = 0, ["message"] = "Success", ["request_id"] = "1", ["data"] = answer(text.Length == 0 ? [] : (JsonObject)JsonNode.Parse(text)!) });
    }

    private static IResult TikTokTokens(SimulatedMarket market)
    {
        var (access, renewal) = market.Grant();
        return Results.Json(new JsonObject
        {
            ["code"] = 0, ["message"] = "success", ["data"] = new JsonObject { ["access_token"] = access, ["access_token_expire_in"] = (market.Now() + market.Lifetime).ToUnixTimeSeconds(), ["refresh_token"] = renewal, ["seller_name"] = market.ShopName },
        });
    }

    private static IResult TikTokError(int code, string message) => Results.Json(new JsonObject { ["code"] = code, ["message"] = message, ["request_id"] = "1", ["data"] = new JsonObject() });

    private static void MapPages(WebApplication app)
    {
        app.MapGet("/markets", (SimulatedMarkets all) => Page($"""
            <h1>Practice marketplaces</h1><p>Nothing here is real. App <code>{SimulatedMarket.AppId}</code>, service <code>{SimulatedMarket.ServiceId}</code>, key <code>{all.Shopee.AppSecret}</code> for Shopee and <code>{all.TikTok.AppSecret}</code> for TikTok Shop.</p>
            {Show("shopee", all.Shopee)}{Show("tiktok", all.TikTok)}
            """));
        app.MapPost("/markets/{key}/offer", async (string key, HttpContext context, SimulatedMarkets all) =>
        {
            var form = await context.Request.ReadFormAsync();
            Find(all, key).Offer(form["title"].ToString(), form["sku"].ToString() is { Length: > 0 } sku ? sku : null, decimal.Parse(form["price"].ToString(), CultureInfo.InvariantCulture), isAlone: key == "shopee");
            return Results.Redirect("/markets");
        }).DisableAntiforgery();
        app.MapPost("/markets/{key}/buy/{item}/{model}", (string key, string item, string model, SimulatedMarkets all) =>
        {
            var listing = Find(all, key).Listings[(item, model)];
            Find(all, key).Buy(new SimulatedLine(listing, 1, listing.Price));
            return Results.Redirect("/markets");
        }).DisableAntiforgery();
        app.MapPost("/markets/{key}/move/{number}", async (string key, string number, HttpContext context, SimulatedMarkets all) =>
        {
            var market = Find(all, key);
            market.Move(market.Orders[number], (await context.Request.ReadFormAsync())["status"].ToString(), "The customer changed their mind");
            return Results.Redirect("/markets");
        }).DisableAntiforgery();

        static SimulatedMarket Find(SimulatedMarkets all, string key) => key == "tiktok" ? all.TikTok : all.Shopee;

        static string Show(string key, SimulatedMarket market) => $"""
            <section id="{key}"><h2>{key}</h2>
            <form method="post" action="/markets/{key}/offer"><input name="title" placeholder="Title" required> <input name="sku" placeholder="SKU"> <input name="price" placeholder="Price" value="100000" required> <button>Offer it</button></form>
            {string.Concat(market.Listings.Values.Select(l => $"""<form method="post" action="/markets/{key}/buy/{l.ItemId}/{l.ModelId}"><p>{WebUtility.HtmlEncode(l.Title)} ({WebUtility.HtmlEncode(l.Sku)}), stock: <strong>{l.Stock}</strong> <button>Buy {WebUtility.HtmlEncode(l.Title)}</button></p></form>"""))}
            {string.Concat(market.Orders.Values.OrderByDescending(o => o.CreatedAt).Select(o => $"""<form method="post" action="/markets/{key}/move/{o.Number}"><p>{o.Number}, now: <strong>{o.Status}</strong> {string.Concat(market.Stages.Select(s => $"<button name=\"status\" value=\"{s}\">{s}</button> "))}</p></form>"""))}
            </section>
            """;
    }

    private static IEnumerable<SimulatedMarketOrder> Changed(SimulatedMarket market, long from, long until) => market.Orders.Values.Where(o => o.UpdatedAt.ToUnixTimeSeconds() >= from && o.UpdatedAt.ToUnixTimeSeconds() <= until);

    private static string Hmac(string key, string text) => Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes(text)));

    private static JsonArray Array<T>(IEnumerable<T> items, Func<T, JsonNode> make) => new([.. items.Select(make)]);

    private static async Task<JsonObject> ReadAsync(HttpContext context) => (await context.Request.ReadFromJsonAsync<JsonObject>())!;

    private static IResult Page(string html) => Results.Content($"<!DOCTYPE html><meta charset=\"utf-8\"><title>Practice marketplaces</title><body style=\"font-family:sans-serif;max-width:60rem;margin:2rem auto\">{html}</body>", "text/html");
}
