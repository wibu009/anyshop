using System.Net;
using System.Text;
using System.Text.Json.Nodes;

namespace AnyShop.CarrierSimulator;

public static class SimulatorApp
{
    private static readonly Dictionary<string, (string Status, string Name)[]> Ways = new()
    {
        ["ghn"] = [("picked", "Picked up"), ("transporting", "On the road"), ("delivering", "Out for delivery"), ("delivered", "Delivered"), ("delivery_fail", "Nobody at home"), ("returning", "Comes back"), ("returned", "Back in the shop"), ("lost", "Lost"), ("cancel", "Cancelled")],
        ["ghtk"] = [("3", "Picked up"), ("7", "Came in vain"), ("4", "Out for delivery"), ("5", "Delivered"), ("10", "Delayed"), ("9", "Nobody at home"), ("20", "Comes back"), ("21", "Back in the shop"), ("13", "Lost"), ("-1", "Cancelled")],
    };

    public static WebApplication Build(string[] args, Simulator? simulator = null, SimulatedInvoices? invoices = null, SimulatedMarkets? markets = null)
    {
        var builder = WebApplication.CreateSlimBuilder(args);
        builder.Services.AddSingleton(simulator ?? new Simulator());
        builder.Services.AddSingleton(invoices ?? new SimulatedInvoices());
        builder.Services.AddSingleton(markets ?? new SimulatedMarkets());
        builder.Services.AddHttpClient();
        var mailPort = builder.Configuration.GetValue<int?>("MailPort");
        if (mailPort is not null)
        {
            builder.Services.AddSingleton(services => ActivatorUtilities.CreateInstance<SimulatedMailbox>(services, mailPort.Value));
            builder.Services.AddHostedService(services => services.GetRequiredService<SimulatedMailbox>());
        }

        var app = builder.Build();
        app.Use(async (context, next) =>
        {
            var all = context.RequestServices.GetRequiredService<Simulator>();
            context.Request.EnableBuffering();
            using var reader = new StreamReader(context.Request.Body, Encoding.UTF8, leaveOpen: true);
            var body = await reader.ReadToEndAsync();
            context.Request.Body.Position = 0;
            var isApi = context.Request.Path.StartsWithSegments("/shiip") || (context.Request.Path.StartsWithSegments("/services") && !context.Request.Path.StartsWithSegments("/services/einvoiceapplication"));
            if (isApi)
            {
                all.Requests.Enqueue((context.Request.Path + context.Request.QueryString, body));
                if (all.IsAway)
                {
                    context.Abort();
                    return;
                }

                if (context.Request.Headers["Token"] != all.ValidToken)
                {
                    if (!string.IsNullOrEmpty(context.Request.Headers["X-Client-Source"]))
                    {
                        // The documentation of GHTK also has this answer, without any words.
                        context.Response.StatusCode = 403;
                        return;
                    }

                    context.Response.StatusCode = 401;
                    await context.Response.WriteAsJsonAsync(context.Request.Path.StartsWithSegments("/shiip")
                        ? new JsonObject { ["code"] = 401, ["message"] = "Token is not valid!", ["data"] = null }
                        : new JsonObject { ["success"] = false, ["message"] = "Cần cung cấp token hợp lệ", ["error_code"] = "20101" });
                    return;
                }
            }

            await next();
        });
        MapGhn(app);
        MapGhtk(app);
        InvoiceApi.Map(app);
        MarketApi.Map(app);
        MapPage(app);
        if (mailPort is not null)
        {
            // The newest first.
            app.MapGet("/mails", (SimulatedMailbox mailbox) => mailbox.Mails.Reverse());
            app.MapGet("/mailbox", (SimulatedMailbox mailbox) => Page($"<h1>Practice mailbox</h1><p>Nothing here ever reached anybody.</p>{string.Concat(mailbox.Mails.Reverse().Select(m => $"<h2>{WebUtility.HtmlEncode(m.Subject)}</h2><p>To {WebUtility.HtmlEncode(m.Recipient)}</p><pre style=\"white-space:pre-wrap\">{WebUtility.HtmlEncode(m.Body)}</pre>"))}"));
        }

        return app;
    }

    private static void MapGhn(WebApplication app)
    {
        var api = app.MapGroup("/shiip/public-api");
        api.MapGet("/v2/shop/all", () => Ghn(new JsonObject
        {
            ["last_offset"] = 200995,
            ["shops"] = new JsonArray(new JsonObject { ["_id"] = int.Parse(Simulator.GhnShop), ["name"] = "GHN Shirt Shop", ["phone"] = "0395297295", ["address"] = "28 Thành Thái, Quận 10, Thành phố Hồ Chí Minh", ["ward_code"] = "21007", ["district_id"] = 1452, ["status"] = 1 }),
        }));
        api.MapGet("/v3/master-data/province/all", () => Ghn(new JsonArray(
            new JsonObject { ["_id"] = 1000001, ["name"] = "Hồ Chí Minh", ["extension_names"] = new JsonArray("hcm"), ["type"] = "province", ["status"] = 1 },
            new JsonObject { ["_id"] = 1000002, ["name"] = "Hà Nội", ["type"] = "province", ["status"] = 1 })));
        // GHN writes some names with the accent in another place than the state does.
        api.MapGet("/v3/master-data/ward/all-by-province-id", (int province_id) => Ghn(province_id != 1000001 ? null : new JsonArray(
            new JsonObject { ["_id"] = 1003646, ["name"] = "Phường Vũng Tàu", ["type"] = "ward", ["parent_id"] = 1000001, ["status"] = 1 },
            new JsonObject { ["_id"] = 1003647, ["name"] = "Phường Hoà Hưng", ["type"] = "ward", ["parent_id"] = 1000001, ["status"] = 1 },
            new JsonObject { ["_id"] = 1003648, ["name"] = "Phường Sài Gòn", ["type"] = "ward", ["parent_id"] = 1000001, ["status"] = 1 },
            new JsonObject { ["_id"] = 1003649, ["name"] = "Xã Thanh An", ["type"] = "ward", ["parent_id"] = 1000001, ["status"] = 1 })));
        api.MapPost("/v2/shipping-order/preview", async (HttpContext context, Simulator all) =>
        {
            var request = await ReadAsync(context);
            return Check(context, request, all) ?? Ghn(new JsonObject { ["order_code"] = "", ["fee"] = new JsonObject(), ["total_fee"] = GhnFee(request), ["expected_delivery_time"] = InDays(2) });
        });
        api.MapPost("/v2/shipping-order/create", async (HttpContext context, Simulator all) =>
        {
            var request = await ReadAsync(context);
            if (Check(context, request, all) is { } refused)
            {
                return refused;
            }

            await (all.Hold ?? Task.CompletedTask);
            var parcel = all.Add("ghn", (string)request["client_order_code"]!, request, (decimal)request["cod_amount"]!, GhnFee(request), "ready_to_pick");
            if (all.LosesNextAnswer)
            {
                all.LosesNextAnswer = false;
                context.Abort();
                return Results.Empty;
            }

            return Ghn(new JsonObject { ["order_code"] = parcel.Code, ["fee"] = new JsonObject { ["main_service"] = parcel.Fee }, ["total_fee"] = parcel.Fee, ["expected_delivery_time"] = InDays(2) });
        });
        api.MapGet("/v2/shipping-order/detail", async (string order_code, Simulator all) =>
        {
            var answer = GhnDetail(all.Parcels.GetValueOrDefault(order_code));
            if (all.HoldNextAnswer is { } hold)
            {
                all.HoldNextAnswer = null;
                await hold;
            }

            return answer;
        });
        api.MapGet("/v2/shipping-order/detail-by-client-code", (string client_order_code, Simulator all) => GhnDetail(all.Parcels.Values.FirstOrDefault(p => p.Carrier == "ghn" && p.Reference == client_order_code)));
        api.MapPost("/v2/switch-status/cancel", async (HttpContext context, Simulator all) =>
        {
            var code = (string)(await ReadAsync(context))["order_codes"]![0]!;
            if (all.Parcels.GetValueOrDefault(code) is not { } parcel)
            {
                return GhnError("Lỗi gọi API: corev2_tenant_order_detail - Đơn hàng không tồn tại");
            }

            var isEarly = parcel.Status is "ready_to_pick" or "picking" or "cancel";
            var before = parcel.Status;
            parcel.Status = isEarly ? "cancel" : parcel.Status;
            return Ghn(new JsonArray(new JsonObject { ["order_code"] = code, ["result"] = isEarly, ["message"] = isEarly ? "OK" : $"Không được phép cập nhật {before} => cancel" }));
        });
        api.MapPost("/v2/a5/gen-token", async (HttpContext context, Simulator all) =>
            all.Parcels.ContainsKey((string)(await ReadAsync(context))["order_codes"]![0]!) ? Ghn(new JsonObject { ["token"] = "1b744cae-8005-11f1-b50f-ba37616041ec" }) : GhnError("Đơn hàng không tồn tại"));
        app.MapGet("/a5/public-api/printA5", (string token) => Page($"<h1>Practice label</h1><p>{WebUtility.HtmlEncode(token)}</p>"));

        IResult? Check(HttpContext context, JsonObject request, Simulator all) =>
            context.Request.Headers["ShopId"] != Simulator.GhnShop ? GhnError("Token does not own the shop")
            : request["is_new_to_address"]?.GetValue<bool>() != true || request["to_ward_name"] is null || request["to_province_name"] is null || (int?)request["weight"] is null or 0 ? GhnError("Sai thông tin đầu vào. Vui lòng thử lại.")
            : (string?)request["to_ward_name"] == all.RefusedWard ? GhnError("calculate fee error: calculate service fee error: route not found service")
            : (string?)request["to_phone"] is not { Length: >= 9 } ? GhnError("Số điện thoại không hợp lệ") : null;
    }

    private static void MapGhtk(WebApplication app)
    {
        var api = app.MapGroup("/services");
        api.MapGet("/shipment/list_pick_add", () => Results.Json(new JsonObject
        {
            ["success"] = true, ["message"] = "",
            ["data"] = new JsonArray(
                new JsonObject { ["pick_address_id"] = Simulator.GhtkPickUp, ["address"] = "105 Lĩnh Nam, Hà Nội", ["pick_tel"] = "0987654321", ["pick_name"] = "Store 1" },
                new JsonObject { ["pick_address_id"] = "88260", ["address"] = "1312 Lê Quang Định, TP Hồ Chí Minh", ["pick_tel"] = "0987654321", ["pick_name"] = "Store 2" }),
        }));
        api.MapGet("/shipment/fee", (string ward, int weight, Simulator all) => Results.Json(new JsonObject
        {
            ["success"] = true, ["message"] = "",
            ["fee"] = new JsonObject { ["name"] = "area1", ["fee"] = GhtkFee(weight), ["insurance_fee"] = 0, ["delivery_type"] = "only_hanoi", ["extFees"] = new JsonArray(), ["delivery"] = ward != all.RefusedWard },
        }));
        api.MapPost("/shipment/order/", async (HttpContext context, Simulator all) =>
        {
            var request = await ReadAsync(context);
            var order = request["order"]!.AsObject();
            foreach (var field in new[] { "id", "pick_name", "pick_address", "pick_tel", "pick_province", "pick_ward", "name", "address", "province", "ward", "tel" })
            {
                if (string.IsNullOrEmpty((string?)order[field]))
                {
                    return Results.Json(new JsonObject { ["success"] = false, ["message"] = $"Thiếu thông tin {field}" }, statusCode: 422);
                }
            }

            var reference = (string)order["id"]!;
            if (all.Parcels.Values.FirstOrDefault(p => p.Carrier == "ghtk" && p.Reference == reference) is { } known)
            {
                return Results.Json(new JsonObject
                {
                    ["success"] = false, ["message"] = "Mã đơn hàng của bạn đã tồn tại trên hệ thống GHTK",
                    ["error"] = new JsonObject { ["code"] = "ORDER_ID_EXIST", ["partner_id"] = reference, ["ghtk_label"] = known.Code, ["created"] = "2016-11-02T12:18:39+07:00", ["status"] = 2 },
                });
            }

            await (all.Hold ?? Task.CompletedTask);
            // Without another word, the weights of the products are kilograms.
            var grams = (int)(request["products"]!.AsArray().Sum(p => (decimal)p!["weight"]! * (int)p["quantity"]!) * 1000);
            var parcel = all.Add("ghtk", reference, request, (decimal)order["pick_money"]!, GhtkFee(grams), "2");
            if (all.LosesNextAnswer)
            {
                all.LosesNextAnswer = false;
                context.Abort();
                return Results.Empty;
            }

            return Results.Json(new JsonObject
            {
                ["success"] = true, ["message"] = "",
                ["order"] = new JsonObject { ["partner_id"] = reference, ["label"] = parcel.Code, ["area"] = "1", ["fee"] = $"{parcel.Fee}", ["insurance_fee"] = "0", ["estimated_pick_time"] = $"Sáng {InDays(1)[..10]}", ["estimated_deliver_time"] = $"Chiều {InDays(3)[..10]}", ["status_id"] = 2 },
            });
        });
        api.MapGet("/shipment/v2/{code}", (string code, Simulator all) => FindGhtk(all, code) is not { } parcel ? GhtkError("Không tìm thấy đơn hàng") : Results.Json(new JsonObject
        {
            ["success"] = true, ["message"] = "",
            ["order"] = new JsonObject { ["label_id"] = parcel.Code, ["partner_id"] = parcel.Reference, ["status"] = parcel.Status, ["status_text"] = parcel.Status switch { "7" => "Không lấy được hàng", "8" => "Hoãn lấy hàng", _ => "…" }, ["ship_money"] = $"{parcel.Fee}", ["insurance"] = "0", ["deliver_date"] = InDays(3)[..10], ["pick_money"] = parcel.Collects, ["is_freeship"] = "1" },
        }));
        api.MapPost("/shipment/cancel/{code}", (string code, Simulator all) =>
        {
            if (FindGhtk(all, code) is not { } parcel || parcel.Status is not ("1" or "2" or "12"))
            {
                return GhtkError("Đơn đã lấy hàng, không thể hủy đơn.");
            }

            parcel.Status = "-1";
            return Results.Json(new JsonObject { ["success"] = true, ["message"] = "", ["log_id"] = "1" });
        });
        api.MapGet("/label/{code}", (string code, Simulator all) => FindGhtk(all, code) is null
            ? GhtkError("Mã vận đơn không hợp lệ, không tìm thấy vận đơn") : Results.File("%PDF-1.4\n% Practice label\n%%EOF"u8.ToArray(), "application/pdf"));
    }

    /// <summary>Somebody plays the driver here.</summary>
    private static void MapPage(WebApplication app)
    {
        app.MapGet("/", (Simulator all) => Page($"""
            <h1>Practice carriers</h1><p>This page plays GHN and GHTK. Nobody comes. The token for both is <code>{Simulator.Token}</code>.</p>
            {string.Concat(all.Parcels.Values.OrderByDescending(p => p.Code).Select(p => $"""
                <form method="post" action="/move/{p.Code}"><h2>{p.Carrier.ToUpperInvariant()} {p.Code}</h2>
                <p>{WebUtility.HtmlEncode(p.Reference)}, {p.Collects:#,0} VND to collect, now: <strong>{p.Status}</strong></p>
                <p>{string.Concat(Ways[p.Carrier].Select(w => $"<button name=\"status\" value=\"{w.Status}\">{w.Name}</button> "))}</p></form>
                """))}
            """));
        app.MapPost("/move/{code}", async (string code, HttpContext context, Simulator all, IHttpClientFactory clients) =>
        {
            var parcel = all.Parcels[code];
            parcel.Status = (await context.Request.ReadFormAsync())["status"].ToString();
            // In reality, the owner enters this address in the portal of the carrier.
            if (Environment.GetEnvironmentVariable("SIMULATOR_NOTIFY") is { Length: > 0 } address)
            {
                var (type, body) = Simulator.Notify(parcel);
                try
                {
                    await clients.CreateClient().PostAsync(new Uri(address), new StringContent(body, Encoding.UTF8, type));
                }
                catch (HttpRequestException)
                {
                    // A lost message is normal. The shop also asks by itself.
                }
            }

            return Results.Redirect("/");
        }).DisableAntiforgery();
    }

    private static SimulatedParcel? FindGhtk(Simulator all, string code) => all.Parcels.Values.FirstOrDefault(p => p.Carrier == "ghtk" && (p.Code == code || p.Reference == code));

    private static decimal GhnFee(JsonObject request) => 20_900 + Math.Max(0, (int)request["weight"]! - 1000) / 500 * 5_000;

    private static decimal GhtkFee(int weight) => 30_400 + Math.Max(0, weight - 1000) / 500 * 4_000;

    /// <summary>The carriers count days in Vietnam, where a new one begins seven hours before the one of UTC.</summary>
    private static string InDays(int days) => DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).AddDays(days).ToString("yyyy-MM-dd'T'12:00:00'Z'", System.Globalization.CultureInfo.InvariantCulture);

    private static IResult GhnDetail(SimulatedParcel? parcel) => parcel is null ? GhnError("Lỗi gọi API: corev2_tenant_order_detail - Đơn hàng không tồn tại") : Ghn(new JsonObject
    {
        ["order_code"] = parcel.Code, ["client_order_code"] = parcel.Reference, ["status"] = parcel.Status, ["shop_id"] = int.Parse(Simulator.GhnShop), ["cod_amount"] = parcel.Collects,
        ["is_cod_transferred"] = parcel.IsPaidOut, ["cod_transfer_date"] = null, ["leadtime"] = InDays(2),
    });

    private static IResult Ghn(JsonNode? data) => Results.Json(new JsonObject { ["code"] = 200, ["message"] = "Success", ["data"] = data });

    private static IResult GhnError(string message) =>
        Results.Json(new JsonObject { ["code"] = 400, ["message"] = message, ["data"] = null, ["code_message"] = "USER_ERR_COMMON", ["code_message_value"] = "Sai thông tin đầu vào. Vui lòng thử lại." }, statusCode: 400);

    private static IResult GhtkError(string message) => Results.Json(new JsonObject { ["success"] = false, ["message"] = message });

    private static async Task<JsonObject> ReadAsync(HttpContext context) => (await JsonNode.ParseAsync(context.Request.Body))!.AsObject();

    private static IResult Page(string body) => Results.Content($$"""
        <!doctype html><html lang="en"><meta charset="utf-8"><meta name="viewport" content="width=device-width"><title>Practice carriers</title>
        <style>body { font: 1rem/1.5 system-ui; max-width: 46rem; margin: 6vh auto; padding: 0 1rem } button { font: inherit; padding: .4rem .7rem; margin: 0 .25rem .25rem 0 } h2 { margin-bottom: 0 }</style>
        {{body}}</html>
        """, "text/html");
}
