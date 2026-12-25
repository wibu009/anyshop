using System.Globalization;
using System.Text.Json.Nodes;
using AnyShop.Common.Domain;
using AnyShop.Modules.Accounting.Application.Invoices;
using AnyShop.Modules.Accounting.Domain.Invoices;

namespace AnyShop.Modules.Accounting.Infrastructure.Invoices;

/// <summary>
/// Viettel SInvoice, version 2 of its web service. The official document could not be opened while this was written, so the
/// format follows a public client and guides from 2026. docs/OPERATIONS.md says what to compare before the first real invoice.
/// </summary>
internal sealed class ViettelInvoices(ViettelHttp http) : IInvoiceProvider
{
    /// <summary>What the forms are for: 1 has a tax rate on every line, and 2 is for a shop that pays its tax from the turnover.</summary>
    private static readonly string[] Kinds = ["1", "2"];

    /// <summary>The code for goods without a tax rate: they are not subject to the value added tax.</summary>
    private const int NoTax = -2;
    /// <summary>How the provider may say that it has no such invoice.</summary>
    private static readonly string[] NotFound = ["NOT_FOUND", "không tìm thấy", "không tồn tại"];
    private const string NobodyWantsIt = "Khách lẻ không lấy hóa đơn";
    private const string Delivery = "Phí giao hàng";
    private const string CashOrBank = "TM/CK";
    private const int MostLettersOfName = 500;

    /// <summary>Vietnam has no summer time.</summary>
    private static readonly TimeSpan Vietnam = TimeSpan.FromHours(7);

    public ProviderInfo Info { get; } = new("viettel", "Viettel SInvoice", "VND", "The user name and the password of your account at SInvoice. The user name begins with your tax code. An account with only the rights for the web service is the safest.");

    public async Task<ProviderAnswer<IReadOnlyList<InvoiceForm>>> GetFormsAsync(ProviderAccount account, CancellationToken ct)
    {
        var forms = new List<InvoiceForm>();
        foreach (var kind in Kinds)
        {
            var reply = await http.PostAsync(account, "InvoiceUtilsWS/getInvoiceTemplates", new JsonObject { ["taxCode"] = TaxCodeOf(account), ["invoiceType"] = kind }, ct);
            if (reply.IsLockedOut)
            {
                return ProviderAnswer<IReadOnlyList<InvoiceForm>>.LockedOut(reply.Problem);
            }

            if (reply.Body is null || reply.IsBroken)
            {
                return ProviderAnswer<IReadOnlyList<InvoiceForm>>.None;
            }

            // A shop that has only one of the two kinds gets an error for the other one.
            forms.AddRange((reply.Body["template"] as JsonArray ?? []).Where(t => t.Text("templateCode") is not null && t.Text("invoiceSeri") is not null).Select(t => new InvoiceForm(t.Text("templateCode")!, t.Text("invoiceSeri")!)));
        }

        return new ProviderAnswer<IReadOnlyList<InvoiceForm>>([.. forms.Distinct()]);
    }

    public bool IsSameKind(string form, string other) => form[0] == other[0];

    public async Task<ProviderAnswer<IssuedInvoice>> IssueAsync(ProviderAccount account, InvoiceOrder order, CancellationToken ct)
    {
        var reply = await http.PostAsync(account, $"InvoiceWS/createInvoice/{Uri.EscapeDataString(TaxCodeOf(account))}", Write(order), ct);
        return reply.Body?["result"].Text("invoiceNo") is { } number
            ? new IssuedInvoice(number, reply.Body["result"].Text("reservationCode"), reply.Body["result"].Text("codeOfTax"), IssuedAt: null) : Refuse<IssuedInvoice>(reply);
    }

    public async Task<ProviderAnswer<IssuedInvoice>> FindAsync(ProviderAccount account, Guid id, CancellationToken ct)
    {
        var reply = await http.PostFormAsync(account, "InvoiceWS/searchInvoiceByTransactionUuid", new Dictionary<string, string> { ["supplierTaxCode"] = TaxCodeOf(account), ["transactionUuid"] = id.ToString() }, ct);
        if (reply.Body is null || reply.IsLockedOut || reply.IsBroken)
        {
            return Refuse<IssuedInvoice>(reply);
        }

        var found = reply.Body["result"] switch
        {
            JsonArray { Count: > 0 } all => all[0],
            JsonObject one => one,
            _ => null,
        };
        if (found is null)
        {
            // Every other mistake must not look like this, or the shop would write a second invoice.
            var isSure = reply.Body["result"] is JsonArray && reply.Body.Text("errorCode") is null;
            return isSure || NotFound.Any(w => reply.Problem?.Contains(w, StringComparison.OrdinalIgnoreCase) == true || reply.Body.Text("errorCode")?.Contains(w, StringComparison.OrdinalIgnoreCase) == true)
                ? ProviderAnswer<IssuedInvoice>.Unknown : ProviderAnswer<IssuedInvoice>.Refused(reply.Problem);
        }

        // Without a number, it is not ready yet.
        return found.Text("invoiceNo") is { } number
            ? new IssuedInvoice(number, found.Text("reservationCode"), found.Text("codeOfTax"), found.Number("issueDate") is > 0 and var time ? DateTimeOffset.FromUnixTimeMilliseconds((long)time) : null)
            : ProviderAnswer<IssuedInvoice>.None;
    }

    public async Task<ProviderAnswer<byte[]>> GetFileAsync(ProviderAccount account, string form, string number, CancellationToken ct)
    {
        var reply = await http.PostAsync(account, "InvoiceUtilsWS/getInvoiceRepresentationFile",
            new JsonObject { ["supplierTaxCode"] = TaxCodeOf(account), ["invoiceNo"] = number, ["templateCode"] = form, ["fileType"] = "PDF" }, ct);
        if (reply.Body.Text("fileToBytes") is not { } text)
        {
            return Refuse<byte[]>(reply);
        }

        var bytes = new byte[text.Length];
        // What the content says counts, and not what the answer claims.
        return Convert.TryFromBase64String(text, bytes, out var length) && bytes.AsSpan(0, length).StartsWith("%PDF"u8) ? bytes[..length] : ProviderAnswer<byte[]>.None;
    }

    private static ProviderAnswer<T> Refuse<T>(ViettelReply reply)
        where T : class => reply.IsLockedOut ? ProviderAnswer<T>.LockedOut(reply.Problem) : reply.IsBroken ? ProviderAnswer<T>.Broken(reply.Problem)
        : reply.Body is null ? ProviderAnswer<T>.None : ProviderAnswer<T>.Refused(reply.Problem) with { IsKnown = reply.Problem?.Replace("_", "", StringComparison.Ordinal).Contains("transactionUuid", StringComparison.OrdinalIgnoreCase) == true };

    /// <summary>A user name can have a part behind the tax code, such as <c>0100109106-215_shop</c>.</summary>
    private static string TaxCodeOf(ProviderAccount account) => account.UserName.Split('_', '@')[0];

    private static JsonObject Write(InvoiceOrder order)
    {
        var hasRates = !order.Form.Form.StartsWith('2');
        var takesOff = order.Kind == InvoiceKind.Adjustment;
        var lines = order.Content.Lines;
        // On a form without tax rates, the price is what the customer paid.
        var amounts = lines.Select(l => hasRates ? l.Net : l.Net + l.Tax).ToList();
        var tax = hasRates ? order.Content.Tax : 0;
        var body = new JsonObject
        {
            ["generalInvoiceInfo"] = General(order),
            ["buyerInfo"] = Buyer(order.Content.Buyer),
            ["sellerInfo"] = new JsonObject(),
            ["payments"] = new JsonArray(new JsonObject { ["paymentMethodName"] = CashOrBank }),
            ["itemInfo"] = new JsonArray([.. lines.Select((l, i) =>
            {
                var item = new JsonObject
                {
                    ["lineNumber"] = i + 1, ["selection"] = 1, ["itemCode"] = l.Sku, ["itemName"] = l.Sku is null ? Delivery : l.Name.Length > MostLettersOfName ? l.Name[..MostLettersOfName] : l.Name,
                    // After all discounts, so quantity times price is the amount.
                    ["unitPrice"] = Clean(Math.Round(amounts[i] / l.Quantity, 6)), ["quantity"] = Clean(l.Quantity), ["itemTotalAmountWithoutTax"] = Clean(amounts[i]), ["itemDiscount"] = 0,
                };
                if (UnitOf(l.Unit) is { } unit)
                {
                    item["unitName"] = unit;
                }

                if (hasRates)
                {
                    (item["taxPercentage"], item["taxAmount"]) = (Rate(l.TaxRate), Clean(l.Tax));
                }

                if (takesOff)
                {
                    item["isIncreaseItem"] = false;
                }

                return (JsonNode)item;
            })]),
            ["summarizeInfo"] = new JsonObject
            {
                ["sumOfTotalLineAmountWithoutTax"] = Clean(amounts.Sum()), ["totalAmountWithoutTax"] = Clean(amounts.Sum()), ["totalTaxAmount"] = Clean(tax),
                ["totalAmountWithTax"] = Clean(order.Content.Total), ["discountAmount"] = 0,
            },
        };
        if (takesOff)
        {
            var sum = body["summarizeInfo"]!;
            (sum["isTotalAmountPos"], sum["isTotalTaxAmountPos"], sum["isTotalAmtWithoutTaxPos"]) = (false, false, false);
        }

        if (hasRates)
        {
            body["taxBreakdowns"] = new JsonArray([.. lines.GroupBy(l => l.TaxRate).Select(g => (JsonNode)new JsonObject
            {
                ["taxPercentage"] = Rate(g.Key), ["taxableAmount"] = Clean(g.Sum(l => l.Net)), ["taxAmount"] = Clean(g.Sum(l => l.Tax)),
            })]);
        }

        return body;
    }

    private static JsonObject General(InvoiceOrder order)
    {
        var general = new JsonObject
        {
            ["invoiceType"] = order.Form.Form[..1], ["templateCode"] = order.Form.Form, ["invoiceSeries"] = order.Form.Series, ["currencyCode"] = "VND", ["exchangeRate"] = 1,
            // The provider recognizes the same invoice by it. Without a time, it takes the current one, because the law wants no invoice of yesterday.
            ["transactionUuid"] = order.Id.ToString(), ["paymentStatus"] = true, ["cusGetInvoiceRight"] = true, ["adjustmentType"] = "1",
        };
        if (order.RefersTo is { } first)
        {
            var takesOff = order.Kind == InvoiceKind.Adjustment;
            var day = first.IssuedAt.ToOffset(Vietnam);
            var words = $"{(takesOff ? "Điều chỉnh giảm" : "Thay thế")} cho hóa đơn điện tử số {first.Number} ngày {day.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}";
            general["adjustmentType"] = takesOff ? "5" : "3";
            if (takesOff)
            {
                // About money, and not about words.
                general["adjustmentInvoiceType"] = "1";
            }

            general["originalInvoiceId"] = first.Number;
            general["originalInvoiceIssueDate"] = first.IssuedAt.ToUnixTimeMilliseconds();
            general["originalTemplateCode"] = first.Form;
            general["additionalReferenceDesc"] = words;
            general["additionalReferenceDate"] = first.IssuedAt.ToUnixTimeMilliseconds();
            general["invoiceNote"] = words;
        }

        return general;
    }

    private static JsonObject Buyer(InvoiceBuyer buyer)
    {
        if (buyer.IsNobody)
        {
            return new JsonObject { ["buyerName"] = NobodyWantsIt, ["buyerNotGetInvoice"] = "1", ["buyerEmail"] = buyer.Email };
        }

        return new JsonObject
        {
            ["buyerName"] = buyer.Name, ["buyerLegalName"] = buyer.Company, ["buyerTaxCode"] = buyer.TaxCode, ["buyerAddressLine"] = buyer.Address, ["buyerEmail"] = buyer.Email,
        };
    }

    private static string? UnitOf(UnitOfMeasure unit) => unit switch
    {
        UnitOfMeasure.Kilogram => "kg",
        UnitOfMeasure.Meter => "m",
        UnitOfMeasure.Liter => "lít",
        _ => null,
    };

    private static decimal Rate(decimal rate) => rate == 0 ? NoTax : Clean(rate);

    /// <summary>Without zeros at the end.</summary>
    private static decimal Clean(decimal number) => number / 1.0000000000000000000000000000m;
}
