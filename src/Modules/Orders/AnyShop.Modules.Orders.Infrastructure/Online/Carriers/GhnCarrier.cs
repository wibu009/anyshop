using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using AnyShop.Common.Domain;
using AnyShop.Modules.Orders.Application.Online.Carriers;
using AnyShop.Modules.Orders.Application.Online.Places;
using AnyShop.Modules.Orders.Domain.Online;

namespace AnyShop.Modules.Orders.Infrastructure.Online.Carriers;

/// <summary>Giao Hàng Nhanh, as https://developer.ghn.vn described its interface in December 2026. It counts in VND, grams and centimeters.</summary>
internal sealed class GhnCarrier(CarrierHttp http, CarrierOptions options, GhnPlaces places) : ICarrier
{
    /// <summary>From this weight on, GHN sends it as heavy goods and wants to know the size of every parcel.</summary>
    private const int Heavy = 20_000;

    /// <summary>The most that GHN pays for if it loses something.</summary>
    private const decimal MostInsured = 5_000_000;

    /// <summary>Not picked up yet, wanted for another reason. A person can say more in the portal.</summary>
    private const string OtherReason = "GHN-CANCEL-OTHER";

    public CarrierInfo Info { get; } = new("ghn", "GHN", "VND",
        "Sign in on developer.ghn.vn and copy the token under \"Manage token\". The test system is on developer.ghn.dev, with an account and a token of its own.", CodeHelp: null, GivesDay: true);

    public async Task<CarrierAnswer<IReadOnlyList<PickUpPlace>>> GetPickUpsAsync(CarrierAccount account, CancellationToken ct)
    {
        var answer = await SendAsync(HttpMethod.Get, account, "v2/shop/all?offset=0&limit=200", null, ct);
        return Read<IReadOnlyList<PickUpPlace>>(answer, data =>
            [.. (data["shops"] as JsonArray ?? []).Where(s => s.Text("_id") is not null && s.Text("status") is null or "1")
                .Select(s => new PickUpPlace(s.Text("_id")!, s.Text("name") ?? "GHN", s.Text("address") ?? ""))]);
    }

    public async Task<CarrierAnswer<CarrierQuote>> QuoteAsync(CarrierAccount account, Parcel parcel, CancellationToken ct)
    {
        // The same as an order, but GHN only calculates.
        var answer = await SendAsync(HttpMethod.Post, account, "v2/shipping-order/preview", await WriteAsync(account, parcel, isOrder: false, ct), ct);
        return Read<CarrierQuote>(answer, data => data.Number("total_fee") is { } fee ? new CarrierQuote(fee, data.Day("expected_delivery_time")) : null);
    }

    public async Task<CarrierAnswer<CarrierAcceptance>> BookAsync(CarrierAccount account, Parcel parcel, CancellationToken ct)
    {
        // With a "client_order_code" that it knows, GHN gives the first order again.
        var answer = await SendAsync(HttpMethod.Post, account, "v2/shipping-order/create", await WriteAsync(account, parcel, isOrder: true, ct), ct);
        return Read<CarrierAcceptance>(answer, data => data.Text("order_code") is { } code ? new CarrierAcceptance(code, data.Number("total_fee"), data.Day("expected_delivery_time")) : null);
    }

    public async Task<CarrierAnswer<CarrierNews>> AskAsync(CarrierAccount account, string? code, string reference, CancellationToken ct)
    {
        var answer = await SendAsync(HttpMethod.Get, account, code is null
            ? $"v2/shipping-order/detail-by-client-code?client_order_code={Uri.EscapeDataString(reference)}"
            : $"v2/shipping-order/detail?order_code={Uri.EscapeDataString(code)}", null, ct);
        return ReadAnswer<CarrierNews>(answer, data => data.Text("order_code") is not { } found ? CarrierAnswer<CarrierNews>.None : StageOf(data.Text("status")) is { } stage
            ? new CarrierNews(found, stage, data.Day("leadtime"), data.Number("cod_amount"), data.IsTrue("is_cod_transferred"), data.Text("reason"))
            : CarrierAnswer<CarrierNews>.Refused($"It has a status that AnyShop does not know: {data.Text("status")}"));
    }

    public async Task<CarrierAnswer<CarrierDone>> CancelAsync(CarrierAccount account, string code, CancellationToken ct)
    {
        var answer = await SendAsync(HttpMethod.Post, account, "v2/switch-status/cancel", new JsonObject { ["order_codes"] = new JsonArray(code), ["reason_code"] = OtherReason }, ct);
        if (answer.Body?["data"] is JsonArray { Count: > 0 } all)
        {
            var one = all[0];
            return one.IsTrue("result") ? CarrierDone.Instance : CarrierAnswer<CarrierDone>.Refused(one.Text("message"));
        }

        return Refuse<CarrierDone>(answer);
    }

    public async Task<CarrierAnswer<CarrierLabel>> GetLabelAsync(CarrierAccount account, string code, CancellationToken ct)
    {
        var answer = await SendAsync(HttpMethod.Post, account, "v2/a5/gen-token", new JsonObject { ["order_codes"] = new JsonArray(code) }, ct);
        // This token only opens the label, and only for half an hour.
        return Read<CarrierLabel>(answer, data => data.Text("token") is { } token
            ? new CarrierLabel(new Uri(HostOf(account), $"a5/public-api/printA5?token={Uri.EscapeDataString(token)}"), null) : null);
    }

    public string? ReadCode(IReadOnlyDictionary<string, string> message) => message.GetValueOrDefault("OrderCode");

    private static CarrierStage? StageOf(string? status) => status switch
    {
        "ready_to_pick" or "picking" or "money_collect_picking" => CarrierStage.Waiting,
        "picked" => CarrierStage.PickedUp,
        "storing" or "sorting" or "transporting" => CarrierStage.Moving,
        "delivering" or "money_collect_delivering" => CarrierStage.OutForDelivery,
        "delivered" => CarrierStage.Delivered,
        "delivery_fail" => CarrierStage.NotDelivered,
        "waiting_to_return" or "return" or "return_transporting" or "return_sorting" or "returning" or "return_fail" => CarrierStage.ComingBack,
        "returned" => CarrierStage.CameBack,
        "lost" or "damage" or "scrap" or "exception" => CarrierStage.Lost,
        "cancel" => CarrierStage.Cancelled,
        // A word that is new. Guessing could give goods away.
        _ => null,
    };

    private async Task<JsonObject> WriteAsync(CarrierAccount account, Parcel parcel, bool isOrder, CancellationToken ct)
    {
        var (ward, province) = await places.FindAsync(this, account, parcel.To.Ward, parcel.To.Province, ct);
        var isHeavy = parcel.Box.Weight >= Heavy;
        var body = new JsonObject
        {
            // The customer pays the fee to the shop together with the goods, so the carrier gets it from the shop.
            ["payment_type_id"] = 1,
            ["required_note"] = parcel.MayOpen ? "CHOXEMHANGKHONGTHU" : "KHONGCHOXEMHANG",
            ["to_name"] = parcel.To.Name,
            ["to_phone"] = parcel.To.Phone,
            ["to_address"] = $"{parcel.To.Street}, {parcel.To.Ward}, {parcel.To.Province}",
            ["to_ward_name"] = ward,
            ["to_province_name"] = province,
            ["is_new_to_address"] = true,
            ["cod_amount"] = Whole(parcel.Collect),
            ["insurance_value"] = Whole(Math.Min(parcel.Value, MostInsured)),
            ["order_value"] = Whole(parcel.Value),
            ["service_type_id"] = isHeavy ? 5 : 2,
            ["weight"] = parcel.Box.Weight,
            ["length"] = parcel.Box.Length,
            ["width"] = parcel.Box.Width,
            ["height"] = parcel.Box.Height,
            ["content"] = Short(string.Join(", ", parcel.Items.Select(i => $"{DecimalText.Format(i.Quantity)} x {i.Name}")), 2000),
        };
        if (isOrder)
        {
            body["client_order_code"] = parcel.Reference;
            body["note"] = parcel.Note;
        }

        if (isHeavy)
        {
            // One box. Its size decides the fee.
            body["items"] = new JsonArray(new JsonObject
            {
                ["name"] = Short(parcel.Items.Count > 0 ? parcel.Items[0].Name : "Goods", 512), ["quantity"] = 1, ["price"] = Whole(parcel.Value),
                ["weight"] = parcel.Box.Weight, ["length"] = parcel.Box.Length, ["width"] = parcel.Box.Width, ["height"] = parcel.Box.Height,
            });
        }

        return body;
    }

    internal Task<CarrierReply> SendAsync(HttpMethod method, CarrierAccount account, string path, JsonObject? body, CancellationToken ct)
    {
        var headers = new List<(string, string)> { ("Token", account.Token) };
        if (account.PickUpId.Length > 0)
        {
            headers.Add(("ShopId", account.PickUpId));
        }

        return http.SendAsync(method, new Uri(HostOf(account), $"shiip/public-api/{path}"), headers, body, ct);
    }

    private Uri HostOf(CarrierAccount account) => account.Environment switch
    {
        CarrierEnvironment.Live => options.GhnLive,
        CarrierEnvironment.Sandbox => options.GhnSandbox,
        _ => options.Practice,
    };

    private static CarrierAnswer<T> Read<T>(CarrierReply answer, Func<JsonObject, T?> read)
        where T : class => ReadAnswer(answer, data => read(data) is { } value ? value : CarrierAnswer<T>.None);

    private static CarrierAnswer<T> ReadAnswer<T>(CarrierReply answer, Func<JsonObject, CarrierAnswer<T>> read)
        where T : class =>
        !answer.IsLockedOut && answer.Body.Text("code") == "200" && answer.Body!["data"] is JsonObject data ? read(data) : Refuse<T>(answer);

    /// <summary>GHN says no with 400. Everything else is no clear answer, or it does not talk to the shop at all.</summary>
    private static CarrierAnswer<T> Refuse<T>(CarrierReply answer)
        where T : class
    {
        var code = answer.Body.Text("code");
        if (answer.IsLockedOut || code is "401" or "403")
        {
            return CarrierAnswer<T>.LockedOut(answer.Body is { } body ? MessageOf(body) : null);
        }

        if (code != "400")
        {
            return CarrierAnswer<T>.None;
        }

        var message = MessageOf(answer.Body!);
        return answer.Body.Text("code_message") == "ORDER_NOT_FOUND" || message?.Contains("không tồn tại", StringComparison.OrdinalIgnoreCase) == true ? CarrierAnswer<T>.Unknown : CarrierAnswer<T>.Refused(message);
    }

    /// <summary>In front of the last dash is only the name of a system of GHN.</summary>
    private static string? MessageOf(JsonObject answer)
    {
        var message = answer.Text("message") ?? answer.Text("code_message_value");
        return message is not null && message.StartsWith("Lỗi gọi API", StringComparison.Ordinal) && message.LastIndexOf(" - ", StringComparison.Ordinal) is > 0 and var dash ? message[(dash + 3)..] : message;
    }

    private static long Whole(decimal amount) => (long)Math.Round(amount, MidpointRounding.AwayFromZero);

    private static string Short(string text, int most) => text.Length <= most ? text : text[..most];
}

/// <summary>
/// GHN wants the names of wards exactly as in its own list, which can put an accent in another place ("Hòa" and "Hoà"). It
/// changes about once in years.
/// </summary>
internal sealed class GhnPlaces(TimeProvider clock)
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromHours(24);
    private readonly ConcurrentDictionary<string, (DateTimeOffset At, IReadOnlyList<Place> Places)> _lists = new();

    /// <returns>The names as GHN writes them, or the ones of the shop if its list does not help.</returns>
    public async Task<(string Ward, string Province)> FindAsync(GhnCarrier carrier, CarrierAccount account, string ward, string province, CancellationToken ct)
    {
        if (Best(await LoadAsync(carrier, account, "v3/master-data/province/all?offset=0&limit=200", ct), province, PlaceNames.Provinces) is not { } inProvince)
        {
            return (ward, province);
        }

        var wards = await LoadAsync(carrier, account, $"v3/master-data/ward/all-by-province-id?province_id={Uri.EscapeDataString(inProvince.Id)}&offset=0&limit=200", ct);
        return (Best(wards, ward, PlaceNames.WardsOf(province))?.Name ?? ward, inProvince.Name);
    }

    private async Task<IReadOnlyList<Place>> LoadAsync(GhnCarrier carrier, CarrierAccount account, string path, CancellationToken ct)
    {
        var key = $"{account.Environment} {path}";
        if (_lists.TryGetValue(key, out var known) && clock.GetUtcNow() - known.At < Lifetime)
        {
            return known.Places;
        }

        var answer = await carrier.SendAsync(HttpMethod.Get, account, path, null, ct);
        if (answer.Body?["data"] is not JsonArray { Count: > 0 } data)
        {
            return known.Places ?? [];
        }

        IReadOnlyList<Place> places = [.. data.Where(p => p.Text("_id") is not null && p.Text("name") is not null && p.Text("status") is null or "1").Select(p => new Place(p.Text("_id")!, p.Text("name")!))];
        _lists[key] = (clock.GetUtcNow(), places);
        return places;
    }

    /// <summary>
    /// The name with its accents counts, wherever they are written. Two wards of one province can differ only by an accent, so
    /// plain letters are enough only if they are clear in both lists.
    /// </summary>
    private static Place? Best(IReadOnlyList<Place> places, string name, IEnumerable<string> own)
    {
        var (spoken, code) = (Accents.WithoutPlace(name), PlainLetters.ToCode(name));
        return places.FirstOrDefault(p => Accents.WithoutPlace(p.Name) == spoken)
            ?? (own.Count(o => PlainLetters.ToCode(o) == code) <= 1 && places.Where(p => PlainLetters.ToCode(p.Name) == code).ToList() is [var one] ? one : null);
    }

    private sealed record Place(string Id, string Name);
}

/// <summary>Vietnamese writes one accent for each syllable, and there are two schools about where it stands: "Hòa" and "Hoà".</summary>
internal static class Accents
{
    /// <summary>Every row is a vowel, and then the same one with each of the five tones.</summary>
    private static readonly string[] Vowels = ["aàáảãạ", "ăằắẳẵặ", "âầấẩẫậ", "eèéẻẽẹ", "êềếểễệ", "iìíỉĩị", "oòóỏõọ", "ôồốổỗộ", "ơờớởỡợ", "uùúủũụ", "ưừứửữự", "yỳýỷỹỵ"];

    /// <summary>The words with their tones at the end, so both ways of writing are the same.</summary>
    public static string WithoutPlace(string text)
    {
        var words = text.ToLowerInvariant().Split([' ', '-', '–', '.', '\''], StringSplitOptions.RemoveEmptyEntries);
        return string.Join(' ', words.Select(word =>
        {
            var tones = "";
            var letters = word.Select(c =>
            {
                var row = Vowels.FirstOrDefault(v => v.Contains(c));
                tones += row?.IndexOf(c) is > 0 and var tone ? tone.ToString(System.Globalization.CultureInfo.InvariantCulture) : "";
                return row?[0] ?? c;
            }).ToArray();
            return new string(letters) + tones;
        }));
    }
}
