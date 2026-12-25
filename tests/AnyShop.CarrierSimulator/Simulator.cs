using System.Collections.Concurrent;
using System.Text.Json.Nodes;

namespace AnyShop.CarrierSimulator;

/// <summary>A parcel that a shop has booked.</summary>
public sealed class SimulatedParcel
{
    public required string Carrier { get; init; }
    public required string Code { get; init; }
    public required string Reference { get; init; }

    /// <summary>What the shop sent.</summary>
    public required JsonObject Request { get; init; }

    /// <summary>In the words of the carrier: "delivering" at GHN, and "4" at GHTK.</summary>
    public string Status { get; set; } = "";
    public decimal Collects { get; set; }
    public bool IsPaidOut { get; set; }
    public decimal Fee { get; init; }
}

/// <summary>
/// Plays the carriers GHN and GHTK. It answers in the formats of their documentation (developer.ghn.vn and api.ghtk.vn,
/// December 2026), so it shows what AnyShop understands. It cannot show what the real ones do beyond that.
/// </summary>
public sealed class Simulator
{
    public const string Token = "practice-token";
    public const string GhnShop = "196560";
    public const string GhtkPickUp = "88256";

    private int _next = 1000;

    public ConcurrentDictionary<string, SimulatedParcel> Parcels { get; } = new();

    /// <summary>Every path that was asked, with the body.</summary>
    public ConcurrentQueue<(string Path, string Body)> Requests { get; } = new();

    /// <summary>The key that works now. A shop can make another one in the portal, and the old one is over.</summary>
    public string ValidToken { get; set; } = Token;

    /// <summary>A booking arrives, and the carrier works on it until this is finished.</summary>
    public Task? Hold { get; set; }

    /// <summary>The carrier says where the next parcel is, but its answer is slow and arrives when this is finished.</summary>
    public Task? HoldNextAnswer { get; set; }

    /// <summary>No answer at all, as if the carrier were away.</summary>
    public bool IsAway { get; set; }

    /// <summary>The next booking arrives, but its answer gets lost.</summary>
    public bool LosesNextAnswer { get; set; }

    /// <summary>Wards where nobody goes.</summary>
    public string RefusedWard { get; set; } = "Đặc khu Trường Sa";

    public SimulatedParcel Find(string carrier) => Parcels.Values.Where(p => p.Carrier == carrier).MaxBy(p => p.Code)!;

    public SimulatedParcel Add(string carrier, string reference, JsonObject request, decimal collects, decimal fee, string status)
    {
        // The same reference is the same parcel.
        if (Parcels.Values.FirstOrDefault(p => p.Carrier == carrier && p.Reference == reference) is { } known)
        {
            return known;
        }

        var number = Interlocked.Increment(ref _next);
        var parcel = new SimulatedParcel
        {
            Carrier = carrier, Code = carrier == "ghn" ? $"LAD{number}" : $"S1.A1.{number}", Reference = reference, Request = request, Collects = collects, Fee = fee, Status = status,
        };
        Parcels[parcel.Code] = parcel;
        return parcel;
    }

    /// <summary>What the carrier sends to the shop when something changed.</summary>
    public static (string Type, string Body) Notify(SimulatedParcel parcel) => parcel.Carrier == "ghn"
        ? ("application/json", new JsonObject
        {
            ["ShopID"] = int.Parse(GhnShop), ["Time"] = "2026-12-25T04:49:47.811Z", ["OrderCode"] = parcel.Code, ["ClientOrderCode"] = parcel.Reference, ["Type"] = "switch_status",
            ["Status"] = parcel.Status, ["Reason"] = "", ["CODAmount"] = parcel.Collects, ["CODTransferDate"] = null, ["IsPartialReturn"] = false,
            ["Fee"] = new JsonObject { ["MainService"] = parcel.Fee }, ["TotalFee"] = parcel.Fee,
        }.ToJsonString())
        : ("application/x-www-form-urlencoded", $"label_id={parcel.Code}&partner_id={parcel.Reference}&action_time=2026-12-25T12:18:39+07:00&status_id={parcel.Status}&reason_code=&reason=&weight=2.4&fee={parcel.Fee}&return_part_package=0");
}
