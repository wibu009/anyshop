using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AnyShop.Modules.Payments.Application.Gateways;
using Microsoft.Extensions.Logging;

namespace AnyShop.Modules.Payments.Infrastructure.Gateways;

/// <summary>VNPAY, version 2.1.0 of its interface. It takes only VND, and counts in hundredths of it.</summary>
internal sealed partial class VnpayGateway(HttpClient http, VnpayOptions options, TimeProvider clock, ILogger<VnpayGateway> logger) : IPaymentGateway
{
    public const string Key = "vnpay";
    public const string Code = "code";
    public const string Secret = "secret";

    private const string Version = "2.1.0";
    /// <summary>Charged, but VNPAY suspects fraud and wants to be asked first.</summary>
    private const string Suspicious = "07";

    /// <summary>Charged by the bank, but not finished at VNPAY.</summary>
    private const string Stuck = "04";
    private const string TimeFormat = "yyyyMMddHHmmss";

    /// <summary>VNPAY reads and writes the time of Vietnam, which has no summer time.</summary>
    private static readonly TimeSpan Vietnam = TimeSpan.FromHours(7);

    public GatewayInfo Info { get; } = new(Key, "VNPAY", "Bank cards, bank apps and wallets of Vietnam. VNPAY gives you a code and a secret after you register.",
        ["VND"],
        [
            new GatewayField(Code, "Merchant code", "VNPAY calls it vnp_TmnCode.", 20, IsSecret: false),
            new GatewayField(Secret, "Secret", "VNPAY calls it vnp_HashSecret.", 100, IsSecret: true),
        ]);

    public Task<Uri> StartAsync(GatewayAccount account, PaymentStart payment, CancellationToken ct)
    {
        var values = new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            ["vnp_Version"] = Version,
            ["vnp_Command"] = "pay",
            ["vnp_TmnCode"] = account[Code],
            ["vnp_Amount"] = ToText(payment.Amount),
            ["vnp_CurrCode"] = payment.Currency,
            ["vnp_TxnRef"] = payment.Reference.ToString("N"),
            ["vnp_OrderInfo"] = payment.Text,
            ["vnp_OrderType"] = "other",
            ["vnp_Locale"] = "vn",
            ["vnp_ReturnUrl"] = payment.ReturnTo.AbsoluteUri,
            ["vnp_IpAddr"] = payment.CustomerIp,
            ["vnp_CreateDate"] = ToText(payment.StartedAt),
            ["vnp_ExpireDate"] = ToText(payment.ExpiresAt),
        };
        var query = ToQuery(values);
        return Task.FromResult(new Uri($"{AddressesOf(account).Page}?{query}&vnp_SecureHash={Sign(account, query)}"));
    }

    public async Task<PaymentAnswer> CheckAsync(GatewayAccount account, GatewayPaymentRef payment, CancellationToken ct)
    {
        if (await QueryAsync(account, payment, ct) is not { } answer)
        {
            return PaymentAnswer.NoAnswer;
        }

        // "Not found" also means that the customer never reached the page of VNPAY.
        if (answer.Text("vnp_ResponseCode") == "91")
        {
            return new PaymentAnswer(PaymentState.Waiting, Detail: "VNPAY does not know this payment.");
        }

        // A refunded payment was paid. Its refund has a state of its own.
        var wasPaid = answer.Text("vnp_TransactionType") is "02" or "03";
        return answer.Text("vnp_ResponseCode") != "00" ? PaymentAnswer.NoAnswer
            : wasPaid ? new PaymentAnswer(PaymentState.Unknown, Detail: "This payment has a refund.")
            : ToAnswer(answer.Text("vnp_TransactionStatus"), answer.Text("vnp_Amount"), answer.Text("vnp_TransactionNo"));
    }

    public async Task<RefundAnswer> RefundAsync(GatewayAccount account, RefundOrder refund, CancellationToken ct)
    {
        var (type, amount, number, paidAt) = (refund.Amount == refund.PaidAmount ? "02" : "03", ToText(refund.Amount), refund.PaymentNumber ?? "0",
            ToText(refund.Payment.StartedAt));
        var values = Request(account, "refund", refund.Id, refund.Payment, refund.Text);
        values["vnp_TransactionType"] = type;
        values["vnp_Amount"] = amount;
        values["vnp_TransactionNo"] = number;
        values["vnp_CreateBy"] = "AnyShop";
        values["vnp_SecureHash"] = Sign(account, string.Join('|', values["vnp_RequestId"], Version, "refund", account[Code], type, values["vnp_TxnRef"],
            amount, number, paidAt, "AnyShop", values["vnp_CreateDate"], values["vnp_IpAddr"], refund.Text));
        if (await SendAsync(account, values, RefundAnswerFields, ct) is not { } answer)
        {
            return RefundAnswer.NoAnswer;
        }

        return answer.Text("vnp_ResponseCode") switch
        {
            "00" => ToRefundAnswer(answer),
            // It has this refund already and works on it.
            "94" => new RefundAnswer(RefundState.Waiting),
            "02" or "03" or "91" or "95" or "97" => new RefundAnswer(RefundState.Refused, Detail: $"VNPAY refused it with the code {answer.Text("vnp_ResponseCode")}."),
            _ => RefundAnswer.NoAnswer,
        };
    }

    public async Task<RefundAnswer> CheckRefundAsync(GatewayAccount account, RefundOrder refund, CancellationToken ct)
    {
        if (await QueryAsync(account, refund.Payment, ct) is not { } answer || answer.Text("vnp_ResponseCode") != "00")
        {
            return RefundAnswer.NoAnswer;
        }

        return answer.Text("vnp_TransactionType") is not ("02" or "03") ? NotReceived(refund)
            // The answer is about one refund. If this is not the one, a person has to look.
            : answer.Text("vnp_Amount") != ToText(refund.Amount) ? RefundAnswer.NoAnswer
            : ToRefundAnswer(answer);
    }

    /// <summary>
    /// VNPAY recognizes a repeated request only on the same day (of Vietnam). Later, a refund that is merely slow could be
    /// paid a second time.
    /// </summary>
    private RefundAnswer NotReceived(RefundOrder refund) =>
        refund.RequestedAt.ToOffset(Vietnam).Date == clock.GetUtcNow().ToOffset(Vietnam).Date
            ? new RefundAnswer(RefundState.NotReceived)
            : new RefundAnswer(RefundState.Unknown, Detail: "VNPAY does not know this refund a day later. Look in its portal whether the money went back.");

    public NotifiedPayment? ReadNotification(GatewayAccount account, IReadOnlyDictionary<string, string> message)
    {
        var signed = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var (key, value) in message.Where(m => m.Key.StartsWith("vnp_", StringComparison.Ordinal) && m.Value.Length > 0))
        {
            signed[key] = value;
        }

        signed.Remove("vnp_SecureHashType");
        if (!signed.Remove("vnp_SecureHash", out var signature) || !IsSignedBy(account, ToQuery(signed), signature)
            || Text("vnp_TmnCode") != account[Code] || !Guid.TryParseExact(Text("vnp_TxnRef"), "N", out var reference))
        {
            return null;
        }

        // Two codes: one for the request and one for the money. Only both together are a payment. If they do not fit, the shop asks.
        var status = Text("vnp_ResponseCode") == "00" || Text("vnp_TransactionStatus") != "00" ? Text("vnp_TransactionStatus")
            : Text("vnp_ResponseCode") == Suspicious ? Suspicious : null;
        return new NotifiedPayment(reference, ToAnswer(status, Text("vnp_Amount"), Text("vnp_TransactionNo"), Text("vnp_ResponseCode")));

        string? Text(string key) => signed.GetValueOrDefault(key);
    }

    public IReadOnlyDictionary<string, string> Reply(NotificationOutcome outcome)
    {
        var (code, message) = outcome switch
        {
            NotificationOutcome.Recorded => ("00", "Confirm Success"),
            NotificationOutcome.AlreadyKnown => ("02", "Order already confirmed"),
            NotificationOutcome.NotFound => ("01", "Order not found"),
            NotificationOutcome.NotSigned => ("97", "Fail checksum"),
            _ => ("99", "Unknown error"),
        };
        return new Dictionary<string, string> { ["RspCode"] = code, ["Message"] = message };
    }

    private static readonly string[] QueryAnswerFields =
    [
        "vnp_ResponseId", "vnp_Command", "vnp_ResponseCode", "vnp_Message", "vnp_TmnCode", "vnp_TxnRef", "vnp_Amount", "vnp_BankCode", "vnp_PayDate",
        "vnp_TransactionNo", "vnp_TransactionType", "vnp_TransactionStatus", "vnp_OrderInfo", "vnp_PromotionCode", "vnp_PromotionAmount",
    ];

    private static readonly string[] RefundAnswerFields = [.. QueryAnswerFields.Take(13)];

    private async Task<Answer?> QueryAsync(GatewayAccount account, GatewayPaymentRef payment, CancellationToken ct)
    {
        var values = Request(account, "querydr", Guid.CreateVersion7(), payment, "Check a payment");
        values["vnp_SecureHash"] = Sign(account, string.Join('|', values["vnp_RequestId"], Version, "querydr", account[Code], values["vnp_TxnRef"],
            values["vnp_TransactionDate"], values["vnp_CreateDate"], values["vnp_IpAddr"], values["vnp_OrderInfo"]));
        var answer = await SendAsync(account, values, QueryAnswerFields, ct);
        // The answer must be about this payment, or an old one could be played back.
        return answer is null || answer.Text("vnp_ResponseCode") != "00" || answer.Text("vnp_TxnRef") == values["vnp_TxnRef"] ? answer : null;
    }

    private Dictionary<string, string> Request(GatewayAccount account, string command, Guid id, GatewayPaymentRef payment, string text) => new()
    {
        ["vnp_RequestId"] = id.ToString("N"),
        ["vnp_Version"] = Version,
        ["vnp_Command"] = command,
        ["vnp_TmnCode"] = account[Code],
        ["vnp_TxnRef"] = payment.Reference.ToString("N"),
        ["vnp_OrderInfo"] = text,
        ["vnp_TransactionDate"] = ToText(payment.StartedAt),
        ["vnp_CreateDate"] = ToText(clock.GetUtcNow()),
        ["vnp_IpAddr"] = options.ServerIp,
    };

    /// <returns>Null if there is no answer, or one that VNPAY did not sign.</returns>
    private async Task<Answer?> SendAsync(GatewayAccount account, Dictionary<string, string> values, string[] signedFields, CancellationToken ct)
    {
        try
        {
            using var response = await http.PostAsJsonAsync(AddressesOf(account).Api, values, ct);
            if (!response.IsSuccessStatusCode)
            {
                LogStatus((int)response.StatusCode);
                return null;
            }

            var answer = new Answer(await response.Content.ReadFromJsonAsync<Dictionary<string, JsonElement>>(ct) ?? []);
            var content = string.Join('|', signedFields.Select(f => answer.Text(f) ?? ""));
            if (IsSignedBy(account, content, answer.Text("vnp_SecureHash") ?? ""))
            {
                return answer;
            }

            LogNotSigned(answer.Text("vnp_ResponseCode"));
            return null;
        }
        catch (Exception e) when (e is HttpRequestException or JsonException or NotSupportedException
            || (e is TaskCanceledException or OperationCanceledException && !ct.IsCancellationRequested))
        {
            LogNoAnswer(e.GetType().Name);
            return null;
        }
    }

    /// <param name="reason">More exact than the status, but only messages have it.</param>
    private static PaymentAnswer ToAnswer(string? status, string? amount, string? number, string? reason = null) =>
        !decimal.TryParse(amount, NumberStyles.None, CultureInfo.InvariantCulture, out var hundredths) ? PaymentAnswer.NoAnswer
        : new PaymentAnswer(
            status switch
            {
                "00" => PaymentState.Paid,
                "01" => PaymentState.Waiting,
                Suspicious or Stuck => PaymentState.Held,
                "02" => PaymentState.Failed,
                // Only what is known to have failed has failed.
                _ => PaymentState.Unknown,
            },
            hundredths / 100, number is "0" or "" ? null : number,
            status switch
            {
                Suspicious => "VNPAY suspects fraud. Look at this payment in the merchant portal.",
                Stuck => "The bank took the money, but VNPAY has not finished the payment. Look at it in the merchant portal.",
                not "02" => null,
                _ => reason switch
                {
                    "24" => "It was cancelled.",
                    "11" => "The time to pay was over.",
                    "51" => "There was not enough money on the account.",
                    "65" => "The account has reached its limit for today.",
                    "75" => "The bank is not available at the moment.",
                    "05" or "06" or "10" or "79" => "The password or code was wrong.",
                    _ => null,
                },
            });

    private static RefundAnswer ToRefundAnswer(Answer answer) => new(
        answer.Text("vnp_TransactionStatus") switch
        {
            "00" => RefundState.Done,
            // 05: VNPAY works on it. 06: it gave it to the bank, which can still refuse.
            "05" or "06" => RefundState.Waiting,
            "09" => RefundState.Refused,
            _ => RefundState.Unknown,
        },
        answer.Text("vnp_TransactionNo"));

    private (Uri Page, Uri Api) AddressesOf(GatewayAccount account) => account.Environment switch
    {
        GatewayEnvironment.Live => (options.LivePage, options.LiveApi),
        GatewayEnvironment.Sandbox => On(options.Sandbox),
        _ => On(options.Simulator ?? throw new InvalidOperationException("The practice gateway needs Development and Gateways:Simulator.")),
    };

    private static (Uri Page, Uri Api) On(Uri host) => (new(host, "paymentv2/vpcpay.html"), new(host, "merchant_webapi/api/transaction"));

    /// <summary>The same writing as in the examples of VNPAY, because the signature covers it.</summary>
    private static string ToQuery(IEnumerable<KeyValuePair<string, string>> values) =>
        string.Join('&', values.Select(v => $"{WebUtility.UrlEncode(v.Key)}={WebUtility.UrlEncode(v.Value)}"));

    private static string ToText(decimal amount) => (amount * 100).ToString("0", CultureInfo.InvariantCulture);

    private static string ToText(DateTimeOffset time) => time.ToOffset(Vietnam).ToString(TimeFormat, CultureInfo.InvariantCulture);

    private static string Sign(GatewayAccount account, string content) =>
        Convert.ToHexStringLower(HMACSHA512.HashData(Encoding.UTF8.GetBytes(account[Secret]), Encoding.UTF8.GetBytes(content)));

    private static bool IsSignedBy(GatewayAccount account, string content, string signature) =>
        CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Sign(account, content)), Encoding.ASCII.GetBytes(signature.ToLowerInvariant()));

    [LoggerMessage(LogLevel.Warning, "VNPAY answered with the status {Status}")]
    private partial void LogStatus(int status);

    [LoggerMessage(LogLevel.Warning, "An answer that claims to come from VNPAY has no valid signature (code {Code})")]
    private partial void LogNotSigned(string? code);

    [LoggerMessage(LogLevel.Warning, "VNPAY did not answer: {Reason}")]
    private partial void LogNoAnswer(string reason);

    /// <summary>VNPAY writes some values as numbers and some as text.</summary>
    private sealed record Answer(Dictionary<string, JsonElement> Values)
    {
        public string? Text(string key) => !Values.TryGetValue(key, out var value) || value.ValueKind == JsonValueKind.Null ? null
            : value.ValueKind == JsonValueKind.String ? value.GetString() : value.GetRawText();
    }
}
