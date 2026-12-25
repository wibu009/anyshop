using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using AnyShop.Common.Domain;
using AnyShop.Modules.Orders.Application.Online.Carriers;
using AnyShop.Modules.Orders.Domain.Online;

namespace AnyShop.Modules.Orders.Infrastructure.Online.Carriers;

/// <summary>Giao Hàng Tiết Kiệm, as https://api.ghtk.vn described its interface in December 2026. It counts in VND, and in grams or kilograms.</summary>
internal sealed partial class GhtkCarrier(CarrierHttp http, CarrierOptions options) : ICarrier
{
    /// <summary>The customer may look at the goods.</summary>
    private const int MayOpenTag = 10;

    public CarrierInfo Info { get; } = new("ghtk", "GHTK", "VND",
        "On khachhang.giaohangtietkiem.vn, open the information of the shop, then the API settings, and make a token.",
        "Optional: the code of your shop at GHTK, such as S1234567.", GivesDay: false);

    public async Task<CarrierAnswer<IReadOnlyList<PickUpPlace>>> GetPickUpsAsync(CarrierAccount account, CancellationToken ct)
    {
        var answer = await SendAsync(HttpMethod.Get, account, "services/shipment/list_pick_add", null, ct);
        return Read(answer, a => new CarrierAnswer<IReadOnlyList<PickUpPlace>>(
            [.. (a["data"] as JsonArray ?? []).Where(p => p.Text("pick_address_id") is not null).Select(p => new PickUpPlace(p.Text("pick_address_id")!, p.Text("pick_name") ?? "GHTK", p.Text("address") ?? ""))], null));
    }

    public async Task<CarrierAnswer<CarrierQuote>> QuoteAsync(CarrierAccount account, Parcel parcel, CancellationToken ct)
    {
        var query = string.Join('&', new[]
        {
            ("pick_address_id", account.PickUpId), ("province", parcel.To.Province), ("ward", parcel.To.Ward), ("address", parcel.To.Street),
            ("weight", parcel.Box.Weight.ToString(CultureInfo.InvariantCulture)), ("value", Whole(parcel.Value).ToString(CultureInfo.InvariantCulture)), ("transport", "road"),
        }.Select(p => $"{p.Item1}={Uri.EscapeDataString(p.Item2)}"));
        var answer = await SendAsync(HttpMethod.Get, account, $"services/shipment/fee?{query}", null, ct);
        return Read<CarrierQuote>(answer, a => a["fee"] is not JsonObject fee || fee.Number("fee") is not { } amount ? CarrierAnswer<CarrierQuote>.None
            : fee.Text("delivery") == "false" ? CarrierAnswer<CarrierQuote>.Refused("GHTK does not bring goods to this address yet.")
            // It never says before the order when the goods arrive.
            : new CarrierQuote(amount + (fee.Number("insurance_fee") ?? 0), ArriveOn: null));
    }

    public async Task<CarrierAnswer<CarrierAcceptance>> BookAsync(CarrierAccount account, Parcel parcel, CancellationToken ct)
    {
        var places = await SendAsync(HttpMethod.Get, account, "services/shipment/list_pick_add", null, ct);
        if ((places.Body?["data"] as JsonArray)?.FirstOrDefault(p => p.Text("pick_address_id") == account.PickUpId) is not { } pickUp)
        {
            return Read<CarrierAcceptance>(places, _ => CarrierAnswer<CarrierAcceptance>.Refused("The place where it fetches the goods is gone. Connect the carrier again and choose another one."));
        }

        // GHTK takes its own number of the place first. The documentation wants the rest as well, and has it only as one text.
        var parts = (pickUp.Text("address") ?? "").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

        var order = new JsonObject
        {
            ["id"] = parcel.Reference,
            ["pick_address_id"] = account.PickUpId,
            ["pick_name"] = pickUp.Text("pick_name"),
            ["pick_address"] = pickUp.Text("address"),
            ["pick_tel"] = pickUp.Text("pick_tel"),
            ["pick_province"] = parts.LastOrDefault(),
            ["pick_ward"] = parts.FirstOrDefault(p => p.StartsWith("Phường", StringComparison.OrdinalIgnoreCase) || p.StartsWith("Xã", StringComparison.OrdinalIgnoreCase)) ?? (parts.Length > 1 ? parts[^2] : parts.LastOrDefault()),
            ["name"] = parcel.To.Name,
            ["tel"] = parcel.To.Phone,
            ["address"] = parcel.To.Street,
            ["ward"] = parcel.To.Ward,
            ["province"] = parcel.To.Province,
            // GHTK wants a street or a hamlet. The street is a part of the address here, and this is its word for "none".
            ["hamlet"] = "Khác",
            ["pick_money"] = Whole(parcel.Collect),
            // The customer pays the fee to the shop together with the goods, so the carrier gets it from the shop.
            ["is_freeship"] = 1,
            ["value"] = Whole(parcel.Value),
            ["note"] = parcel.Note,
            ["transport"] = "road",
        };
        if (parcel.MayOpen)
        {
            order["tags"] = new JsonArray(MayOpenTag);
        }

        // The parcel was weighed as a whole, and GHTK counts in kilograms here.
        var products = new JsonArray(new JsonObject
        {
            ["name"] = string.Join(", ", parcel.Items.Select(i => $"{DecimalText.Format(i.Quantity)} x {i.Name}")), ["quantity"] = 1, ["price"] = Whole(parcel.Value), ["weight"] = parcel.Box.Weight / 1000m,
            ["length"] = parcel.Box.Length, ["width"] = parcel.Box.Width, ["height"] = parcel.Box.Height,
        });
        var answer = await SendAsync(HttpMethod.Post, account, "services/shipment/order/?ver=1.5", new JsonObject { ["products"] = products, ["order"] = order }, ct);
        // The answer to the first try got lost. The documentation has two ways to say so, and only one names the parcel.
        if (answer.Body?["error"] is JsonObject error && error.Text("code") == "ORDER_ID_EXIST" && error.Text("ghtk_label") is { } known)
        {
            return new CarrierAcceptance(known, Fee: null, ArriveOn: null);
        }

        if (answer.Body.Text("error_code") == "30107")
        {
            var found = await AskAsync(account, null, parcel.Reference, ct);
            return found.Value is { } first ? new CarrierAcceptance(first.Code, first.Fee, first.ArriveOn) : CarrierAnswer<CarrierAcceptance>.None;
        }

        return Read<CarrierAcceptance>(answer, a => a["order"] is JsonObject made && made.Text("label") is { } label
            ? new CarrierAcceptance(label, made.Number("fee") + (made.Number("insurance_fee") ?? 0), DayIn(made.Text("estimated_deliver_time"))) : CarrierAnswer<CarrierAcceptance>.None);
    }

    public async Task<CarrierAnswer<CarrierNews>> AskAsync(CarrierAccount account, string? code, string reference, CancellationToken ct)
    {
        // It knows its own code and the one of the shop.
        var answer = await SendAsync(HttpMethod.Get, account, $"services/shipment/v2/{Uri.EscapeDataString(code ?? reference)}", null, ct);
        return Read<CarrierNews>(answer, a =>
        {
            if (a["order"] is not JsonObject order || order.Text("label_id") is not { } label)
            {
                return CarrierAnswer<CarrierNews>.None;
            }

            var status = order.Text("status");
            if (StageOf(status) is not { } stage)
            {
                return CarrierAnswer<CarrierNews>.Refused($"It has a status that AnyShop does not know: {status}");
            }

            // Its words for the status are only worth reading if something went wrong.
            var why = status is "7" or "8" or "9" or "10" or "127" or "128" ? order.Text("status_text") : null;
            return new CarrierNews(label, stage, DayIn(order.Text("deliver_date")), order.Number("pick_money"), IsPaidOut: status == "6", why, order.Number("ship_money") + (order.Number("insurance") ?? 0));
        });
    }

    public async Task<CarrierAnswer<CarrierDone>> CancelAsync(CarrierAccount account, string code, CancellationToken ct)
    {
        // The documentation says POST, and its examples say GET.
        var path = $"services/shipment/cancel/{Uri.EscapeDataString(code)}";
        var answer = await SendAsync(HttpMethod.Post, account, path, [], ct);
        if (answer.Status == 0)
        {
            answer = await SendAsync(HttpMethod.Get, account, path, null, ct);
        }

        var done = Read<CarrierDone>(answer, _ => CarrierDone.Instance);
        if (done.Refusal is null || done.IsLockedOut)
        {
            return done;
        }

        // It also says no if the parcel is cancelled already. Only its status tells which one it is.
        return (await AskAsync(account, code, code, ct)).Value?.Stage == CarrierStage.Cancelled ? CarrierDone.Instance : done;
    }

    public async Task<CarrierAnswer<CarrierLabel>> GetLabelAsync(CarrierAccount account, string code, CancellationToken ct)
    {
        var (pdf, answer) = await http.DownloadAsync(new Uri(HostOf(account), $"services/label/{Uri.EscapeDataString(code)}"), Headers(account), ct);
        return pdf is not null ? new CarrierLabel(null, pdf) : Read(answer, _ => CarrierAnswer<CarrierLabel>.None);
    }

    public string? ReadCode(IReadOnlyDictionary<string, string> message) => message.GetValueOrDefault("label_id");

    /// <summary>What the driver types on the way (45, 49, 123, 127, 128, 410) is only a hint and can be wrong. The stage stays the one before.</summary>
    private static CarrierStage? StageOf(string? status) => status switch
    {
        "1" or "2" or "8" or "12" or "123" or "127" or "128" => CarrierStage.Waiting,
        "7" => CarrierStage.NotPickedUp,
        "3" => CarrierStage.PickedUp,
        "4" or "45" or "49" or "410" => CarrierStage.OutForDelivery,
        "5" or "6" => CarrierStage.Delivered,
        "9" => CarrierStage.NotDelivered,
        "10" => CarrierStage.Delayed,
        "13" => CarrierStage.Lost,
        "20" => CarrierStage.ComingBack,
        "21" or "11" => CarrierStage.CameBack,
        "-1" => CarrierStage.Cancelled,
        _ => null,
    };

    private Task<CarrierReply> SendAsync(HttpMethod method, CarrierAccount account, string path, JsonObject? body, CancellationToken ct) =>
        http.SendAsync(method, new Uri(HostOf(account), path), Headers(account), body, ct);

    private static IEnumerable<(string, string)> Headers(CarrierAccount account) =>
        account.Code is { } code ? [("Token", account.Token), ("X-Client-Source", code)] : [("Token", account.Token)];

    private Uri HostOf(CarrierAccount account) => account.Environment switch
    {
        CarrierEnvironment.Live => options.GhtkLive,
        CarrierEnvironment.Sandbox => options.GhtkSandbox,
        _ => options.Practice,
    };

    private static CarrierAnswer<T> Read<T>(CarrierReply answer, Func<JsonObject, CarrierAnswer<T>> read)
        where T : class
    {
        var body = answer.Body;
        if (answer.IsLockedOut || body.Text("error_code") is "20101" or "20102")
        {
            // 403 also means that the token may not do this one thing.
            return CarrierAnswer<T>.LockedOut(body.Text("message"));
        }

        var message = body.Text("message");
        return body.Text("success") switch
        {
            "true" => read(body!),
            "false" when message is not null && (message.Contains("không tìm thấy", StringComparison.OrdinalIgnoreCase) || message.Contains("không tồn tại", StringComparison.OrdinalIgnoreCase)) => CarrierAnswer<T>.Unknown,
            "false" => CarrierAnswer<T>.Refused(message),
            _ => CarrierAnswer<T>.None,
        };
    }

    /// <summary>It writes days as "2017-07-01", and also as "Chiều 2017-07-01" (in the afternoon).</summary>
    private static DateOnly? DayIn(string? text) =>
        text is not null && Day().Match(text) is { Success: true } day && DateOnly.TryParseExact(day.Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;

    private static long Whole(decimal amount) => (long)Math.Round(amount, MidpointRounding.AwayFromZero);

    [GeneratedRegex(@"\d{4}-\d{2}-\d{2}")]
    private static partial Regex Day();
}
