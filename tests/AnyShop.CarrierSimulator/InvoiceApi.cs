using System.Collections.Concurrent;
using System.Text.Json.Nodes;

namespace AnyShop.CarrierSimulator;

/// <summary>
/// Plays the invoices of Viettel SInvoice, as public clients and guides describe its web service in December 2026. It shows
/// what AnyShop sends and understands. It cannot show what the real one does beyond that.
/// </summary>
public sealed class SimulatedInvoices
{
    public const string UserName = "0100109106-215";
    public const string Password = "practice-password";

    /// <summary>The tax code of a company that the tax office does not know.</summary>
    public const string UnknownTaxCode = "9999999999";

    private int _next;

    /// <summary>By the ID that the shop chose.</summary>
    public ConcurrentDictionary<string, (string Number, JsonObject Request, DateTimeOffset At)> Issued { get; } = new();
    public string ValidPassword { get; set; } = Password;
    public string Token { get; set; } = "token-1";
    public int SignIns { get; set; }

    /// <summary>No answer at all.</summary>
    public bool IsAway { get; set; }

    /// <summary>The next invoice is issued, but the shop does not hear about it.</summary>
    public bool LosesNextAnswer { get; set; }

    /// <summary>What the search says instead of an answer.</summary>
    public string? SearchError { get; set; }

    /// <summary>An error of the provider, with the status 500, for every new invoice.</summary>
    public string? CreateError { get; set; }

    /// <summary>The series that works now. A new year needs a new one.</summary>
    public string? OnlySeries { get; set; }

    public string NextNumber(string series) => $"{series}{Interlocked.Increment(ref _next)}";
}

internal static class InvoiceApi
{
    public static void Map(WebApplication app)
    {
        app.MapPost("/auth/login", (JsonObject body, SimulatedInvoices all, HttpContext context) =>
        {
            if (all.IsAway)
            {
                context.Abort();
                return Results.Empty;
            }

            if ((string?)body["username"] != SimulatedInvoices.UserName || (string?)body["password"] != all.ValidPassword)
            {
                return Results.Json(new JsonObject { ["code"] = 400, ["message"] = "BAD_CREDENTIALS", ["data"] = "Tên đăng nhập hoặc mật khẩu không đúng" }, statusCode: 400);
            }

            all.SignIns++;
            return Results.Json(new JsonObject { ["access_token"] = all.Token, ["token_type"] = "bearer", ["expires_in"] = 299 });
        });
        var api = app.MapGroup("/services/einvoiceapplication/api/InvoiceAPI").AddEndpointFilter(async (context, next) =>
        {
            var all = context.HttpContext.RequestServices.GetRequiredService<SimulatedInvoices>();
            if (all.IsAway)
            {
                context.HttpContext.Abort();
                return Results.Empty;
            }

            return context.HttpContext.Request.Headers.Authorization != $"Bearer {all.Token}" ? Results.Json(new JsonObject { ["error"] = "invalid_token", ["error_description"] = "Invalid access token" }, statusCode: 401) : await next(context);
        });
        api.MapPost("/InvoiceUtilsWS/getInvoiceTemplates", (JsonObject body) => Results.Json(new JsonObject
        {
            ["errorCode"] = null, ["description"] = null,
            ["template"] = (string?)body["invoiceType"] == "1"
                ? new JsonArray(new JsonObject { ["templateCode"] = "1/001", ["invoiceSeri"] = "C26MAA" }, new JsonObject { ["templateCode"] = "1/001", ["invoiceSeri"] = "C26MBB" })
                : new JsonArray(new JsonObject { ["templateCode"] = "2/001", ["invoiceSeri"] = "C26MCC" }),
        }));
        api.MapPost("/InvoiceWS/createInvoice/{taxCode}", (string taxCode, JsonObject body, SimulatedInvoices all, HttpContext context) =>
        {
            if (all.CreateError is { } broken)
            {
                return Results.Json(new JsonObject { ["code"] = 500, ["message"] = "INTERNAL_SERVER_ERROR", ["data"] = broken }, statusCode: 500);
            }

            var general = body["generalInvoiceInfo"]!;
            var id = (string)general["transactionUuid"]!;
            if (Check(body, taxCode, all) is { } wrong)
            {
                return Refuse(wrong);
            }

            var number = all.NextNumber((string)general["invoiceSeries"]!);
            if (!all.Issued.TryAdd(id, (number, body, DateTimeOffset.UtcNow)))
            {
                return Refuse("TRANSACTION_UUID_EXISTED");
            }

            if (all.LosesNextAnswer)
            {
                all.LosesNextAnswer = false;
                context.Abort();
                return Results.Empty;
            }

            return Results.Json(new JsonObject
            {
                ["errorCode"] = null, ["description"] = null,
                ["result"] = new JsonObject { ["supplierTaxCode"] = taxCode, ["invoiceNo"] = number, ["transactionID"] = Guid.NewGuid().ToString("N"), ["reservationCode"] = $"LOOKUP{number}", ["codeOfTax"] = $"M1-26-{number}" },
            });
        });
        api.MapPost("/InvoiceWS/searchInvoiceByTransactionUuid", async (HttpContext context, SimulatedInvoices all) =>
        {
            var form = await context.Request.ReadFormAsync();
            var id = form["transactionUuid"].ToString();
            if (all.SearchError is { } wrong)
            {
                return Refuse(wrong);
            }

            return all.Issued.TryGetValue(id, out var found)
                ? Results.Json(new JsonObject
                {
                    ["errorCode"] = null, ["description"] = null, ["transactionUuid"] = id,
                    ["result"] = new JsonArray(new JsonObject { ["supplierTaxCode"] = form["supplierTaxCode"].ToString(), ["invoiceNo"] = found.Number, ["reservationCode"] = $"LOOKUP{found.Number}", ["issueDate"] = found.At.ToUnixTimeMilliseconds(), ["status"] = "1" }),
                })
                : Refuse("NOT_FOUND_DATA");
        });
        api.MapPost("/InvoiceUtilsWS/getInvoiceRepresentationFile", (JsonObject body, SimulatedInvoices all) => all.Issued.Values.Any(i => i.Number == (string?)body["invoiceNo"])
            ? Results.Json(new JsonObject { ["errorCode"] = 200, ["description"] = null, ["fileName"] = "invoice.pdf", ["fileToBytes"] = Convert.ToBase64String("%PDF-1.4\n1 0 obj<</Type/Catalog/Pages 2 0 R>>endobj\n2 0 obj<</Type/Pages/Kids[3 0 R]/Count 1>>endobj\n3 0 obj<</Type/Page/Parent 2 0 R/MediaBox[0 0 300 200]>>endobj\ntrailer<</Root 1 0 R>>\n%%EOF"u8) })
            : Refuse("NOT_FOUND_DATA"));
    }

    private static IResult Refuse(string why) => Results.Json(new JsonObject { ["code"] = 400, ["message"] = "BAD_REQUEST", ["data"] = why }, statusCode: 400);

    /// <summary>What does not add up, or null.</summary>
    private static string? Check(JsonObject body, string taxCode, SimulatedInvoices all)
    {
        var (general, sum, items) = (body["generalInvoiceInfo"]!, body["summarizeInfo"]!, body["itemInfo"]!.AsArray());
        if (taxCode != SimulatedInvoices.UserName)
        {
            return "SUPPLIER_TAX_CODE_INVALID";
        }

        if (all.OnlySeries is { } only && (string?)general["invoiceSeries"] != only)
        {
            return "INVOICE_SERIES_INVALID";
        }

        if ((string?)body["buyerInfo"]!["buyerTaxCode"] == SimulatedInvoices.UnknownTaxCode)
        {
            return "Mã số thuế người mua không tồn tại";
        }

        if (items.Any(i => Math.Abs(((decimal)i!["unitPrice"]! * (decimal)i["quantity"]!) - (decimal)i["itemTotalAmountWithoutTax"]!) > 1))
        {
            return "ITEM_AMOUNT_INVALID";
        }

        if (items.Sum(i => (decimal)i!["itemTotalAmountWithoutTax"]!) != (decimal)sum["totalAmountWithoutTax"]! || items.Sum(i => (decimal?)i!["taxAmount"] ?? 0) != (decimal)sum["totalTaxAmount"]!
            || (decimal)sum["totalAmountWithoutTax"]! + (decimal)sum["totalTaxAmount"]! != (decimal)sum["totalAmountWithTax"]!)
        {
            return "TOTAL_AMOUNT_INVALID";
        }

        // An invoice about another one has to name one that exists.
        return (string?)general["adjustmentType"] is "3" or "5" && !all.Issued.Values.Any(i => i.Number == (string?)general["originalInvoiceId"]) ? "ORIGINAL_INVOICE_NOT_FOUND" : null;
    }
}
