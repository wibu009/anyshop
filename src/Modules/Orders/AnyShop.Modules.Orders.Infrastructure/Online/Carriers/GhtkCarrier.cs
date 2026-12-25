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
        return Read<IReadOnlyList<PickUpPlace>>(answer, a =>
            [.. (a["data"] as JsonArray ?? []).Where(p => p.Text("pick_address_id") is not null).Select(p => new PickUpPlace(p.Text("pick_address_id")!, p.Text("pick_name") ?? "GHTK", p.Text("address") ?? ""))]);
    }

    public async Task<CarrierAnswer<CarrierQuote>> QuoteAsync(CarrierAccount account, Parcel parcel, CancellationToken ct)
    {
        var query = string.Join('&', new[]
        {
            ("pick_address_id", account.PickUpId), ("province", parcel.To.Province), ("ward", parcel.To.Ward), ("address", parcel.To.Street),
            ("weight", parcel.Box.Weight.ToString(CultureInfo.InvariantCulture)), ("value", Whole(parcel.Value).ToString(CultureInfo.InvariantCulture)), ("transport", "road"),
        }.Select(p => $"{p.Item1}={Uri.EscapeDataString(p.Item2)}"));
        var answer = await SendAsync(HttpMethod.Get, account, $"services/shipment/fee?{query}", null, ct);
        return Read<CarrierQuote>(answer, a => a["fee"] is not JsonObject fee || fee.Number("fee") is not { } amount ? null
            : fee.Text("delivery") == "false" ? CarrierAnswer<CarrierQuote>.Refused("GHTK does not bring goods to this address yet.")
            // It never says before the order when the goods arrive.
            : new CarrierQuote(amount + (fee.Number("insurance_fee") ?? 0), ArriveOn: null));
    }

    public async Task<CarrierAnswer<CarrierAcceptance>> BookAsync(CarrierAccount account, Parcel parcel, CancellationToken ct)
    {
        if (await FindPickUpAsync(account, ct) is not { } pickUp)
        {
            return CarrierAnswer<CarrierAcceptance>.None;
        }

        var order = new JsonObject
        {
            ["id"] = parcel.Reference,
            ["pick_address_id"] = account.PickUpId,
            ["pick_name"] = pickUp.Text("pick_name"),
            ["pick_address"] = pickUp.Text("address"),
            ["pick_tel"] = pickUp.Text("pick_tel"),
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
            ["weight_option"] = "gram",
            ["total_weight"] = parcel.Box.Weight,
        };
        if (parcel.MayOpen)
        {
            order["tags"] = new JsonArray(MayOpenTag);
        }

        // Its weights are those of single pieces. The parcel was weighed as a whole.
        var products = new JsonArray(new JsonObject
        {
            ["name"] = string.Join(", ", parcel.Items.Select(i => $"{DecimalText.Format(i.Quantity)} x {i.Name}")), ["quantity"] = 1, ["price"] = Whole(parcel.Value), ["weight"] = parcel.Box.Weight,
            ["length"] = parcel.Box.Length, ["width"] = parcel.Box.Width, ["height"] = parcel.Box.Height,
        });
        var answer = await SendAsync(HttpMethod.Post, account, "services/shipment/order/?ver=1.5", new JsonObject { ["products"] = products, ["order"] = order }, ct);
        if (answer?["error"] is JsonObject error && error.Text("code") == "ORDER_ID_EXIST" && error.Text("ghtk_label") is { } known)
        {
            // The answer to the first try got lost.
            return new CarrierAcceptance(known, Fee: null, ArriveOn: null);
        }

        return Read<CarrierAcceptance>(answer, a => a["order"] is JsonObject made && made.Text("label") is { } label
            ? new CarrierAcceptance(label, made.Number("fee") + (made.Number("insurance_fee") ?? 0), DayIn(made.Text("estimated_deliver_time"))) : null);
    }

    public async Task<CarrierAnswer<CarrierNews>> AskAsync(CarrierAccount account, string? code, string reference, CancellationToken ct)
    {
        // It knows its own code and the one of the shop.
        var answer = await SendAsync(HttpMethod.Get, account, $"services/shipment/v2/{Uri.EscapeDataString(code ?? reference)}", null, ct);
        return Read<CarrierNews>(answer, a => a["order"] is JsonObject order && order.Text("label_id") is { } label && StageOf(order.Text("status")) is { } stage
            ? new CarrierNews(label, stage, DayIn(order.Text("deliver_date")), order.Number("pick_money"), IsPaidOut: order.Text("status") == "6", Reason: null) : null);
    }

    public async Task<CarrierAnswer<CarrierDone>> CancelAsync(CarrierAccount account, string code, CancellationToken ct)
    {
        var answer = await SendAsync(HttpMethod.Get, account, $"services/shipment/cancel/{Uri.EscapeDataString(code)}", null, ct);
        var done = Read<CarrierDone>(answer, _ => CarrierDone.Instance);
        if (done.Refusal is null)
        {
            return done;
        }

        // It also says no if the parcel is cancelled already. Only its status tells which one it is.
        return (await AskAsync(account, code, code, ct)).Value?.Stage == CarrierStage.Cancelled ? CarrierDone.Instance : done;
    }

    public async Task<CarrierAnswer<CarrierLabel>> GetLabelAsync(CarrierAccount account, string code, CancellationToken ct)
    {
        var (pdf, answer) = await http.DownloadAsync(new Uri(HostOf(account), $"services/label/{Uri.EscapeDataString(code)}"), Headers(account), ct);
        return pdf is not null ? new CarrierLabel(null, pdf) : Read<CarrierLabel>(answer, _ => null);
    }

    public string? ReadCode(IReadOnlyDictionary<string, string> message) => message.GetValueOrDefault("label_id");

    /// <summary>What the driver types on the way (45, 49, 123, 127, 128, 410) is only a hint and can be wrong, so it is not a stage.</summary>
    private static CarrierStage? StageOf(string? status) => status switch
    {
        "1" or "2" or "7" or "8" or "12" or "127" or "128" => CarrierStage.Waiting,
        "3" => CarrierStage.PickedUp,
        "4" => CarrierStage.OutForDelivery,
        "5" or "6" => CarrierStage.Delivered,
        "9" => CarrierStage.NotDelivered,
        "10" => CarrierStage.Delayed,
        "13" => CarrierStage.Lost,
        "20" => CarrierStage.ComingBack,
        "21" or "11" => CarrierStage.CameBack,
        "-1" => CarrierStage.Cancelled,
        _ => null,
    };

    private async Task<JsonNode?> FindPickUpAsync(CarrierAccount account, CancellationToken ct) =>
        (await SendAsync(HttpMethod.Get, account, "services/shipment/list_pick_add", null, ct))?["data"] is JsonArray all ? all.FirstOrDefault(p => p.Text("pick_address_id") == account.PickUpId) : null;

    private Task<JsonObject?> SendAsync(HttpMethod method, CarrierAccount account, string path, JsonObject? body, CancellationToken ct) =>
        http.SendAsync(method, new Uri(HostOf(account), path), Headers(account), body, ct);

    private static IEnumerable<(string, string)> Headers(CarrierAccount account) =>
        account.Code is { } code ? [("Token", account.Token), ("X-Client-Source", code)] : [("Token", account.Token)];

    private Uri HostOf(CarrierAccount account) => account.Environment switch
    {
        CarrierEnvironment.Live => options.GhtkLive,
        CarrierEnvironment.Sandbox => options.GhtkSandbox,
        _ => options.Practice,
    };

    private static CarrierAnswer<T> Read<T>(JsonObject? answer, Func<JsonObject, T?> read)
        where T : class =>
        Read(answer, a => read(a) is { } value ? value : CarrierAnswer<T>.None);

    private static CarrierAnswer<T> Read<T>(JsonObject? answer, Func<JsonObject, CarrierAnswer<T>?> read)
        where T : class =>
        answer.Text("success") switch
        {
            "true" => read(answer!) ?? CarrierAnswer<T>.None,
            "false" => CarrierAnswer<T>.Refused(answer.Text("message")),
            _ => CarrierAnswer<T>.None,
        };

    /// <summary>It writes days as "2017-07-01", and also as "Chiều 2017-07-01" (in the afternoon).</summary>
    private static DateOnly? DayIn(string? text) =>
        text is not null && Day().Match(text) is { Success: true } day && DateOnly.TryParseExact(day.Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;

    private static long Whole(decimal amount) => (long)Math.Round(amount, MidpointRounding.AwayFromZero);

    [GeneratedRegex(@"\d{4}-\d{2}-\d{2}")]
    private static partial Regex Day();
}
