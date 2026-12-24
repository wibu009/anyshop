using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace AnyShop.VnpaySimulator;

/// <summary>What the simulator knows about one payment.</summary>
public sealed class SimulatedPayment(IReadOnlyDictionary<string, string> request)
{
    public IReadOnlyDictionary<string, string> Request { get; } = request;
    public string Reference => Request["vnp_TxnRef"];

    /// <summary>In hundredths, like everything at VNPAY.</summary>
    public long Asked => long.Parse(Request["vnp_Amount"], CultureInfo.InvariantCulture);
    public long Amount { get; set; }

    /// <summary>01 not finished, 00 paid, 02 failed, 24 cancelled, 07 paid but suspicious.</summary>
    public string Status { get; set; } = "01";
    public string Number { get; } = RandomNumberGenerator.GetInt32(10_000_000, 99_999_999).ToString(CultureInfo.InvariantCulture);
    public List<SimulatedRefund> Refunds { get; } = [];
}

public sealed record SimulatedRefund(string RequestId, string Type, long Amount, string Number)
{
    /// <summary>05 at VNPAY, 06 at the bank, 00 paid back, 09 refused.</summary>
    public string Status { get; set; } = "05";
}

/// <summary>What goes wrong on purpose.</summary>
public enum Trouble
{
    None,

    /// <summary>The request arrives and is carried out, but its answer gets lost.</summary>
    AnswerIsLost,

    /// <summary>The request never arrives.</summary>
    Unreachable,
    WrongSignature,
}

/// <summary>
/// Plays VNPAY on the developer's own computer and in the tests, from the published description of its interface. It
/// has its own code for signatures, so a mistake in AnyShop does not cancel itself out here.
/// </summary>
public sealed class Simulator
{
    /// <summary>Not a secret: it opens nothing but this simulator.</summary>
    public const string MerchantCode = "ANYSHOP1";
    public const string MerchantSecret = "practice-only-on-this-computer";

    private readonly ConcurrentDictionary<string, SimulatedPayment> _payments = new();

    /// <summary>Applies to the next requests of the shop, until it is changed.</summary>
    public Trouble Trouble { get; set; }

    /// <summary>What a new refund becomes at once.</summary>
    public string RefundStatus { get; set; } = "00";

    public SimulatedPayment? Find(string reference) => _payments.GetValueOrDefault(reference);

    public SimulatedPayment Get(Guid reference) => _payments[reference.ToString("N")];

    /// <summary>The customer arrives on the payment page.</summary>
    /// <returns>Null if the signature is wrong.</returns>
    public SimulatedPayment? Open(string query)
    {
        var parts = query.TrimStart('?').Split('&').Select(p => p.Split('=', 2)).ToDictionary(p => p[0], p => WebUtility.UrlDecode(p[1]));
        var signature = parts["vnp_SecureHash"];
        parts.Remove("vnp_SecureHash");
        // VNPAY signs the sorted query exactly as it is written in the address.
        var signed = string.Join('&', query.TrimStart('?').Split('&').Where(p => !p.StartsWith("vnp_SecureHash=", StringComparison.Ordinal))
            .OrderBy(p => p.Split('=')[0], StringComparer.Ordinal));
        return parts["vnp_TmnCode"] == MerchantCode && Hmac(signed) == signature
            ? _payments.GetOrAdd(parts["vnp_TxnRef"], _ => new SimulatedPayment(parts) { Amount = long.Parse(parts["vnp_Amount"], CultureInfo.InvariantCulture) })
            : null;
    }

    /// <summary>The query that VNPAY sends to the shop, and also adds to the address the customer returns to.</summary>
    public static string Notify(SimulatedPayment payment, string? secret = null)
    {
        var values = new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            ["vnp_Amount"] = payment.Amount.ToString(CultureInfo.InvariantCulture),
            ["vnp_BankCode"] = "NCB",
            ["vnp_CardType"] = "ATM",
            ["vnp_OrderInfo"] = payment.Request["vnp_OrderInfo"],
            ["vnp_PayDate"] = Now(),
            ["vnp_ResponseCode"] = payment.Status == "00" ? "00" : payment.Status == "24" ? "24" : "99",
            ["vnp_TmnCode"] = MerchantCode,
            ["vnp_TransactionNo"] = payment.Status == "00" ? payment.Number : "0",
            ["vnp_TransactionStatus"] = payment.Status == "24" ? "02" : payment.Status,
            ["vnp_TxnRef"] = payment.Reference,
        };
        var query = string.Join('&', values.Select(v => $"{WebUtility.UrlEncode(v.Key)}={WebUtility.UrlEncode(v.Value)}"));
        return $"{query}&vnp_SecureHash={Hmac(query, secret)}";
    }

    /// <summary>The interface for questions and refunds.</summary>
    public JsonObject? Answer(JsonObject request)
    {
        if (Trouble == Trouble.Unreachable)
        {
            return null;
        }

        string Of(string key) => request[key]?.ToString() ?? "";
        var command = Of("vnp_Command");
        var parts = command == "refund"
            ? new[] { "vnp_RequestId", "vnp_Version", "vnp_Command", "vnp_TmnCode", "vnp_TransactionType", "vnp_TxnRef", "vnp_Amount", "vnp_TransactionNo", "vnp_TransactionDate", "vnp_CreateBy", "vnp_CreateDate", "vnp_IpAddr", "vnp_OrderInfo" }
            : ["vnp_RequestId", "vnp_Version", "vnp_Command", "vnp_TmnCode", "vnp_TxnRef", "vnp_TransactionDate", "vnp_CreateDate", "vnp_IpAddr", "vnp_OrderInfo"];
        var isSigned = Of("vnp_TmnCode") == MerchantCode && Hmac(string.Join('|', parts.Select(Of))) == Of("vnp_SecureHash");
        var payment = Find(Of("vnp_TxnRef"));
        var isKnown = payment is not null && payment.Request["vnp_CreateDate"] == Of("vnp_TransactionDate");
        var answer = !isSigned ? Reply("97", "Checksum khong hop le")
            : !isKnown ? Reply("91", "Khong tim thay giao dich")
            : command == "refund" ? Refund(payment!)
            : Describe(payment!, payment!.Refunds.LastOrDefault());
        return Trouble == Trouble.AnswerIsLost ? null : answer;

        JsonObject Refund(SimulatedPayment paid)
        {
            if (paid.Status != "00")
            {
                return Reply("95", "Giao dich khong thanh cong");
            }

            if (paid.Refunds.Any(r => r.RequestId == Of("vnp_RequestId")))
            {
                return Reply("94", "Yeu cau trung lap");
            }

            var amount = long.Parse(Of("vnp_Amount"), CultureInfo.InvariantCulture);
            if (amount > paid.Amount - paid.Refunds.Where(r => r.Status != "09").Sum(r => r.Amount))
            {
                return Reply("03", "So tien khong hop le");
            }

            var refund = new SimulatedRefund(Of("vnp_RequestId"), Of("vnp_TransactionType"), amount,
                RandomNumberGenerator.GetInt32(10_000_000, 99_999_999).ToString(CultureInfo.InvariantCulture)) { Status = RefundStatus };
            paid.Refunds.Add(refund);
            return Describe(paid, refund);
        }

        JsonObject Describe(SimulatedPayment of, SimulatedRefund? refund) => Reply("00", "Success", new()
        {
            ["vnp_TxnRef"] = of.Reference, ["vnp_Amount"] = (refund?.Amount ?? of.Amount).ToString(CultureInfo.InvariantCulture), ["vnp_BankCode"] = "NCB",
            ["vnp_PayDate"] = Now(), ["vnp_TransactionNo"] = refund?.Number ?? (of.Status == "00" ? of.Number : "0"),
            ["vnp_TransactionType"] = refund?.Type ?? "01", ["vnp_TransactionStatus"] = refund?.Status ?? (of.Status == "24" ? "02" : of.Status),
            ["vnp_OrderInfo"] = Of("vnp_OrderInfo"),
        });

        JsonObject Reply(string code, string message, Dictionary<string, string>? more = null)
        {
            var values = new Dictionary<string, string>(more ?? [])
            {
                ["vnp_ResponseId"] = Guid.NewGuid().ToString("N"), ["vnp_Command"] = command, ["vnp_ResponseCode"] = code, ["vnp_Message"] = message,
                ["vnp_TmnCode"] = MerchantCode,
            };
            string[] order = ["vnp_ResponseId", "vnp_Command", "vnp_ResponseCode", "vnp_Message", "vnp_TmnCode", "vnp_TxnRef", "vnp_Amount", "vnp_BankCode",
                "vnp_PayDate", "vnp_TransactionNo", "vnp_TransactionType", "vnp_TransactionStatus", "vnp_OrderInfo",
                .. command == "refund" ? Array.Empty<string>() : ["vnp_PromotionCode", "vnp_PromotionAmount"]];
            var result = new JsonObject();
            foreach (var (key, value) in values)
            {
                result[key] = value;
            }

            result["vnp_SecureHash"] = Hmac(string.Join('|', order.Select(k => values.GetValueOrDefault(k, ""))), Trouble == Trouble.WrongSignature ? "someone else" : null);
            return result;
        }
    }

    private static string Now() => DateTimeOffset.UtcNow.AddHours(7).ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);

    private static string Hmac(string text, string? secret = null)
    {
        using var hmac = new HMACSHA512(Encoding.UTF8.GetBytes(secret ?? MerchantSecret));
        return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
    }
}
