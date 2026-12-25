using System.Net;
using System.Text.Json.Nodes;
using AnyShop.CarrierSimulator;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Outbox;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.IntegrationTests.Online;
using AnyShop.Modules.Accounting.Application.Invoices;
using AnyShop.Modules.Accounting.Domain.Invoices;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.IntegrationTests.Accounting;

/// <summary>Electronic invoices, with a simulator that plays the provider (rules 10.3, 10.4 and 10.11).</summary>
public sealed class InvoiceTests : IAsyncLifetime
{
    private static readonly object Company = new { company = "Công ty Mai", taxCode = "0312345678", address = "1 Lê Lợi", email = "mai@example.test" };
    private CarrierServer _server = null!;
    private Shop _shop = null!;

    private SimulatedInvoices Provider => _server.Invoices;

    public async ValueTask InitializeAsync()
    {
        _server = await CarrierServer.StartAsync();
        _shop = await Shop.StartAsync(_server.Settings);
        await _shop.Owner.ConfirmAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await _shop.DisposeAsync();
        await _server.DisposeAsync();
    }

    [Fact]
    public async Task Only_the_owner_connects_and_nobody_sees_the_password_again()
    {
        var keeper = await _shop.AddStaffAsync([Permission.KeepBooks]);
        Assert.Equal(HttpStatusCode.Forbidden, (await keeper.Client.SendAsync(HttpMethod.Post, "/api/invoices/account/forms", Account())).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await keeper.Client.SendAsync(HttpMethod.Post, "/api/invoices/account", Account())).Status);

        var wrong = await _shop.PostAsync("/api/invoices/account/forms", Account(password: "wrong"));
        Assert.Equal(HttpStatusCode.BadRequest, wrong.Status);
        Assert.Contains("mật khẩu không đúng", wrong.Body);
        // The name becomes a part of an address.
        Assert.Equal(HttpStatusCode.BadRequest, (await _shop.PostAsync("/api/invoices/account/forms", Account(userName: "../../auth"))).Status);
        var forms = (await _shop.PostAsync("/api/invoices/account/forms", Account())).Read<List<InvoiceForm>>();
        Assert.Equal([new("1/001", "C26MAA"), new("1/001", "C26MBB"), new("2/001", "C26MCC")], forms);
        Assert.Equal(HttpStatusCode.BadRequest, (await _shop.PostAsync("/api/invoices/account", Account(series: "C26XXX"))).Status);

        await ConnectAsync();
        var seen = await _shop.Owner.SendAsync(HttpMethod.Get, "/api/invoices/account");
        Assert.DoesNotContain(SimulatedInvoices.Password, seen.Body);
        Assert.Equal(0, await _shop.CountAsync("invoice_accounts", $"row(invoice_accounts.*)::text LIKE '%{SimulatedInvoices.Password}%'"));
        Assert.Equal(0, await _shop.CountAsync("audit_entries", $"row(audit_entries.*)::text LIKE '%{SimulatedInvoices.Password}%'"));
        // The same account again changes its series. Another one has to wait.
        await ConnectAsync("C26MBB");
        Assert.Equal("C26MBB", (await _shop.GetAsync<InvoiceAccountResponse>("/api/invoices/account")).Account!.Series);
        Assert.Equal(1, await _shop.CountAsync("invoice_accounts"));
        Provider.IsAway = true;
        Assert.Equal("provider_silent", (await _shop.PostAsync("/api/invoices/account/forms", Account(password: "another"))).ErrorCode);
    }

    [Fact]
    public async Task An_invoice_has_what_was_sold_and_never_changes()
    {
        await TaxBooksAsync();
        await ConnectAsync();
        var order = await SellAsync(3, discount: 10);
        Assert.True((await WriteAsync(order, Company)).Status == HttpStatusCode.NoContent);
        Assert.Equal(InvoiceStatus.Waiting, Assert.Single((await InvoicesAsync(order)).Invoices).Status);
        await _shop.RunOutboxAsync();

        var invoice = Assert.Single((await InvoicesAsync(order)).Invoices);
        Assert.Equal((InvoiceStatus.Issued, "C26MAA1", "LOOKUPC26MAA1", true, order.Total, order.Tax, null),
            (invoice.Status, invoice.Number, invoice.LookupCode, invoice.Counts, invoice.Total, invoice.Tax, invoice.Buyer.Email));
        var sent = Provider.Issued.Values.Single().Request;
        Assert.Equal(("1", "0312345678", "mai@example.test", 10m, order.Total), (
            (string)sent["generalInvoiceInfo"]!["adjustmentType"]!, (string)sent["buyerInfo"]!["buyerTaxCode"]!, (string)sent["buyerInfo"]!["buyerEmail"]!,
            (decimal)sent["itemInfo"]![0]!["taxPercentage"]!, (decimal)sent["summarizeInfo"]!["totalAmountWithTax"]!));

        // The answer to the first request got lost, and it comes again. Another buyer is another invoice.
        Assert.Equal(HttpStatusCode.NoContent, (await WriteAsync(order, new { company = "Công ty Mai", taxCode = "0312345678", address = "1 Lê Lợi" })).Status);
        Assert.Equal("invoice_exists", (await WriteAsync(order, null)).ErrorCode);
        await Assert.ThrowsAnyAsync<Exception>(() => _shop.Database.ExecuteAsync("UPDATE invoices SET number = 'X'"));
        await Assert.ThrowsAnyAsync<Exception>(() => _shop.Database.ExecuteAsync("DELETE FROM invoices"));
        using var file = await _shop.Owner.GetAsync($"/api/invoices/{invoice.Id}/file");
        Assert.Equal("application/pdf", file.Content.Headers.ContentType!.MediaType);
        await _shop.CheckBooksAsync();
    }

    /// <summary>The worst that can happen: the provider has the invoice, and the shop does not know.</summary>
    [Fact]
    public async Task A_lost_answer_never_makes_a_second_invoice()
    {
        await ConnectAsync();
        var order = await SellAsync();
        await WriteAsync(order, null);
        Provider.LosesNextAnswer = true;
        await _shop.RunOutboxAsync();
        Assert.Equal((InvoiceStatus.Waiting, true), Assert.Single((await InvoicesAsync(order)).Invoices) is var waiting ? (waiting.Status, waiting.Problem is not null) : default);
        Provider.IsAway = true;
        await LaterAsync(minutes: 5);
        Provider.IsAway = false;
        await LaterAsync(minutes: 5);
        Assert.Equal("C26MAA1", Assert.Single((await InvoicesAsync(order)).Invoices).Number);
        Assert.Single(Provider.Issued);
        Assert.Equal("1", (string)Provider.Issued.Values.Single().Request["buyerInfo"]!["buyerNotGetInvoice"]!);
    }

    [Fact]
    public async Task Every_sale_gets_an_invoice_after_a_while_and_the_counter_can_be_faster()
    {
        await ConnectAsync();
        await _shop.SetAsync("invoice-every-sale", true);
        await _shop.SetAsync("invoice-wait", 15);
        var (company, nobody) = (await SellAsync(), await SellAsync());
        await _shop.RunOutboxAsync();
        Assert.Empty(Provider.Issued);
        await WriteAsync(company, Company);
        await LaterAsync(minutes: 16);
        Assert.Equal(("Công ty Mai", (string?)null), (Assert.Single((await InvoicesAsync(company)).Invoices).Buyer.Company, Assert.Single((await InvoicesAsync(nobody)).Invoices).Buyer.Company));
        Assert.Equal(2, Provider.Issued.Count);

        // Goods that came back before the invoice was written are not on it, and need no other one.
        var early = await SellAsync(2);
        await _shop.ReturnPartAsync(early, 1);
        await LaterAsync(minutes: 16);
        await LaterAsync(minutes: 16);
        Assert.Equal(80_000, Assert.Single((await InvoicesAsync(early)).Invoices).Total);
        var gone = await SellAsync();
        await _shop.ReturnPartAsync(gone, 1);
        await LaterAsync(minutes: 16);
        Assert.Empty((await InvoicesAsync(gone)).Invoices);
    }

    [Fact]
    public async Task Goods_that_come_back_are_taken_off_with_an_invoice_that_names_the_first_one()
    {
        await TaxBooksAsync();
        await ConnectAsync();
        var order = await SellAsync(3, discount: 1);
        await WriteAsync(order, Company);
        // The first invoice has no number yet that the other one could name.
        Provider.IsAway = true;
        await _shop.RunOutboxAsync();
        await _shop.ReturnPartAsync(order, 1);
        await _shop.RunOutboxAsync();
        Provider.IsAway = false;
        await LaterAsync(minutes: 10);
        await LaterAsync(minutes: 10);
        await _shop.ReturnPartAsync(order, 2);
        await _shop.RunOutboxAsync();

        var all = (await InvoicesAsync(order)).Invoices;
        Assert.Equal([InvoiceKind.Original, InvoiceKind.Adjustment, InvoiceKind.Adjustment], all.Select(i => i.Kind));
        Assert.All(all, i => Assert.Equal(InvoiceStatus.Issued, i.Status));
        // Together, they take off exactly what was on the first one.
        Assert.Equal((all[0].Total, all[0].Tax), (all[1].Total + all[2].Total, all[1].Tax + all[2].Tax));
        var sent = Provider.Issued[all[1].Id.ToString()].Request;
        Assert.Equal(("5", "1", all[0].Number, false), ((string)sent["generalInvoiceInfo"]!["adjustmentType"]!, (string)sent["generalInvoiceInfo"]!["adjustmentInvoiceType"]!,
            (string)sent["generalInvoiceInfo"]!["originalInvoiceId"]!, (bool)sent["itemInfo"]![0]!["isIncreaseItem"]!));
        Assert.Contains($"cho hóa đơn điện tử số {all[0].Number} ngày", (string)sent["generalInvoiceInfo"]!["additionalReferenceDesc"]!);
        Assert.Equal("invoice_adjusted", (await _shop.PostAsync($"/api/orders/{order.Id}/invoices/{all[0].Id}/replace", new { id = Guid.NewGuid(), buyer = Company })).ErrorCode);
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task A_wrong_buyer_needs_another_invoice_and_somebody_who_keeps_the_books()
    {
        await ConnectAsync();
        var order = await SellAsync();
        await WriteAsync(order, null);
        await _shop.RunOutboxAsync();
        var first = Assert.Single((await InvoicesAsync(order)).Invoices);
        var path = $"/api/orders/{order.Id}/invoices/{first.Id}/replace";
        var body = new { id = Guid.NewGuid(), buyer = Company };
        var cashier = await _shop.AddStaffAsync([Permission.Sell]);
        Assert.Equal(HttpStatusCode.Forbidden, (await cashier.Client.SendAsync(HttpMethod.Post, path, body)).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync(path, body)).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync(path, body)).Status);
        await _shop.RunOutboxAsync();

        var all = (await InvoicesAsync(order)).Invoices;
        Assert.Equal([(InvoiceKind.Original, false), (InvoiceKind.Replacement, true)], all.Select(i => (i.Kind, i.Counts)));
        Assert.Equal(("3", first.Number), Provider.Issued[body.id.ToString()].Request["generalInvoiceInfo"] is var sent ? ((string)sent!["adjustmentType"]!, (string)sent["originalInvoiceId"]!) : default);
        // The old one does not count any more, so nothing can replace it again. Goods come off the new one.
        Assert.Equal("invoice_not_issued", (await _shop.PostAsync(path, new { id = Guid.NewGuid(), buyer = Company })).ErrorCode);
        await _shop.ReturnPartAsync(order, 1);
        await _shop.RunOutboxAsync();
        Assert.Equal(all[1].Id, (await InvoicesAsync(order)).Invoices[2].RefersToId);
    }

    [Fact]
    public async Task A_refused_invoice_does_not_undo_the_sale_and_somebody_repairs_it()
    {
        await ConnectAsync();
        var order = await SellAsync(2);
        Assert.Equal(HttpStatusCode.BadRequest, (await WriteAsync(order, new { company = "Mai", taxCode = "12", address = "x" })).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await WriteAsync(order, new { company = "Mai" })).Status);
        await WriteAsync(order, new { company = "Mai", taxCode = SimulatedInvoices.UnknownTaxCode, address = "x" });
        await _shop.RunOutboxAsync();
        var refused = Assert.Single((await InvoicesAsync(order)).Invoices);
        Assert.Equal((InvoiceStatus.Refused, "Mã số thuế người mua không tồn tại"), (refused.Status, refused.Problem));
        Assert.Equal(1, (await _shop.GetAsync<InvoicesResponse>("/api/invoices?status=Refused")).ToRepair);

        // A piece came back in the meantime, so the next try is only about the other one.
        await _shop.ReturnPartAsync(order, 1);
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync($"/api/orders/{order.Id}/invoices/{refused.Id}/again", new { buyer = Company })).Status);
        await _shop.RunOutboxAsync();
        var issued = Assert.Single((await InvoicesAsync(order)).Invoices);
        Assert.Equal((InvoiceStatus.Issued, 80_000m), (issued.Status, issued.Total));

        // Or somebody writes it in the portal, and then AnyShop leaves it alone.
        await _shop.SetAsync("invoice-every-sale", true);
        await _shop.SetAsync("invoice-wait", 0);
        Provider.ValidPassword = "changed";
        Provider.Token = "token-2";
        var other = await SellAsync();
        await _shop.RunOutboxAsync();
        Assert.Contains("mật khẩu không đúng", (await _shop.GetAsync<InvoiceAccountResponse>("/api/invoices/account")).Account!.Problem);
        Assert.Equal(InvoiceStatus.Waiting, Assert.Single((await InvoicesAsync(other)).Invoices).Status);
        await ConnectAsync(password: "changed");
        await _shop.RunOutboxAsync();
        Assert.Equal(InvoiceStatus.Issued, Assert.Single((await InvoicesAsync(other)).Invoices).Status);
        Assert.Null((await _shop.GetAsync<InvoiceAccountResponse>("/api/invoices/account")).Account!.Problem);
    }

    /// <summary>An error of the search is no proof that there is no invoice.</summary>
    [Fact]
    public async Task Only_a_clear_answer_leads_to_another_try()
    {
        await ConnectAsync();
        var order = await SellAsync();
        await WriteAsync(order, Company);
        Provider.LosesNextAnswer = true;
        Provider.SearchError = "SYSTEM_BUSY";
        await _shop.RunOutboxAsync();
        for (var i = 0; i < 10; i++)
        {
            await LaterAsync(minutes: 31);
        }

        var waiting = Assert.Single((await InvoicesAsync(order)).Invoices);
        Assert.Equal((InvoiceStatus.Waiting, "SYSTEM_BUSY"), (waiting.Status, waiting.Problem));
        Assert.Equal(1, (await _shop.GetAsync<InvoicesResponse>("/api/invoices")).ToRepair);
        Provider.SearchError = null;
        await LaterAsync(minutes: 31);
        Assert.Equal("C26MAA1", Assert.Single((await InvoicesAsync(order)).Invoices).Number);
        Assert.Single(Provider.Issued);
    }

    /// <summary>The provider is there, but always fails. Somebody has to hear why, and not only that nobody answers.</summary>
    [Fact]
    public async Task An_error_that_never_ends_reaches_a_person()
    {
        await ConnectAsync();
        var order = await SellAsync();
        await WriteAsync(order, null);
        Provider.CreateError = "NUMBER_RANGE_EMPTY";
        for (var i = 0; i < 12; i++)
        {
            await LaterAsync(minutes: 31);
        }

        var refused = Assert.Single((await InvoicesAsync(order)).Invoices);
        Assert.Equal((InvoiceStatus.Refused, "NUMBER_RANGE_EMPTY"), (refused.Status, refused.Problem));
        await _shop.RunWorkerAsync();
        Assert.Contains("NUMBER_RANGE_EMPTY", Assert.Single(_shop.Factory.Mailbox.Mails, m => m.Subject.Contains("invoice was refused")).Body);
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync($"/api/orders/{order.Id}/invoices/{refused.Id}/give-up", new { })).Status);

        // Maybe somebody wrote it in the portal, so a cashier does not write another one.
        var cashier = await _shop.AddStaffAsync([Permission.Sell]);
        Assert.Equal(HttpStatusCode.Forbidden, (await cashier.Client.SendAsync(HttpMethod.Post, $"/api/orders/{order.Id}/invoices", new { })).Status);
        Provider.CreateError = null;
        Assert.Equal(HttpStatusCode.NoContent, (await WriteAsync(order, null)).Status);
        await LaterAsync(minutes: 31);
        Assert.Equal([InvoiceStatus.Dropped, InvoiceStatus.Issued], (await InvoicesAsync(order)).Invoices.Select(i => i.Status));
    }

    /// <summary>The first sales of January, with the series of the year before.</summary>
    [Fact]
    public async Task Another_series_repairs_everything_that_was_refused()
    {
        await ConnectAsync();
        var (sold, back) = (await SellAsync(), await SellAsync(2));
        await WriteAsync(back, Company);
        await _shop.RunOutboxAsync();
        Provider.OnlySeries = "C26MBB";
        await WriteAsync(sold, null);
        await _shop.ReturnPartAsync(back, 1);
        await _shop.RunOutboxAsync();
        Assert.Equal(2, (await _shop.GetAsync<InvoicesResponse>("/api/invoices")).ToRepair);
        await ConnectAsync("C26MBB");
        await _shop.RunOutboxAsync();
        Assert.Equal(0, (await _shop.GetAsync<InvoicesResponse>("/api/invoices")).ToRepair);
        Assert.StartsWith("C26MBB", Assert.Single((await InvoicesAsync(sold)).Invoices).Number);
        Assert.StartsWith("C26MBB", (await InvoicesAsync(back)).Invoices[1].Number);
    }

    /// <summary>The account can change while nobody knows what became of an invoice.</summary>
    [Fact]
    public async Task Disconnecting_and_another_form_never_lead_to_a_second_or_a_wrong_invoice()
    {
        await ConnectAsync();
        var order = await SellAsync(2);
        await WriteAsync(order, Company);
        Provider.LosesNextAnswer = true;
        await _shop.RunOutboxAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync("/api/invoices/account/remove", new { })).Status);
        await LaterAsync(minutes: 5);
        var stopped = Assert.Single((await InvoicesAsync(order)).Invoices);
        Assert.Equal(InvoiceStatus.Refused, stopped.Status);
        var path = $"/api/orders/{order.Id}/invoices/{stopped.Id}";
        Assert.Equal("invoice_may_exist", (await _shop.PostAsync($"{path}/give-up", new { })).ErrorCode);
        Assert.Equal("invoice_may_exist", (await _shop.PostAsync($"{path}/again", new { buyer = new { name = "Somebody else" } })).ErrorCode);

        // The same account again, but now with the form without tax rates.
        await ConnectAsync("C26MCC", form: "2/001");
        await LaterAsync(minutes: 5);
        var issued = Assert.Single((await InvoicesAsync(order)).Invoices);
        Assert.Equal((InvoiceStatus.Issued, "1/001", "C26MAA1"), (issued.Status, issued.Form, issued.Number));
        Assert.Equal(1, await _shop.CountAsync("invoice_accounts"));

        // An invoice with tax rates cannot be adjusted on a form without them.
        await _shop.ReturnPartAsync(order, 1);
        await _shop.RunOutboxAsync();
        Assert.Contains("another kind of form", (await InvoicesAsync(order)).Invoices[1].Problem);
        await ConnectAsync();
        await _shop.RunOutboxAsync();
        Assert.Equal(InvoiceStatus.Issued, (await InvoicesAsync(order)).Invoices[1].Status);
        Assert.Equal(2, Provider.Issued.Count);
        await _shop.CheckBooksAsync();
    }

    /// <summary>A shop that pays its tax from the turnover has no tax on its invoices.</summary>
    [Fact]
    public async Task A_form_without_tax_rates_shows_what_the_customer_paid()
    {
        await TaxBooksAsync();
        await ConnectAsync("C26MCC", form: "2/001");
        var order = await SellAsync(3, discount: 1);
        await WriteAsync(order, null);
        await _shop.RunOutboxAsync();
        var sent = Provider.Issued.Values.Single().Request;
        Assert.Equal((order.Total, 0m, order.Total), ((decimal)sent["summarizeInfo"]!["totalAmountWithoutTax"]!, (decimal)sent["summarizeInfo"]!["totalTaxAmount"]!, (decimal)sent["summarizeInfo"]!["totalAmountWithTax"]!));
        Assert.Null(sent["itemInfo"]![0]!["taxPercentage"]);
    }

    /// <summary>The backup is older than the invoice, so the shop does not know it any more.</summary>
    [Fact]
    public async Task After_a_restore_the_provider_still_has_the_first_invoice()
    {
        await ConnectAsync();
        var order = await SellAsync();
        await WriteAsync(order, Company);
        await _shop.RunOutboxAsync();
        await _shop.Database.ExecuteAsync("ALTER TABLE invoices DISABLE TRIGGER USER; DELETE FROM invoices; ALTER TABLE invoices ENABLE TRIGGER USER");
        await WriteAsync(order, null);
        await _shop.RunOutboxAsync();
        var invoice = Assert.Single((await InvoicesAsync(order)).Invoices);
        Assert.Equal((InvoiceStatus.Issued, "C26MAA1"), (invoice.Status, invoice.Number));
        Assert.Contains("Compare the buyer", invoice.Problem);
        Assert.Single(Provider.Issued);
    }

    [Fact]
    public async Task The_details_of_a_person_stay_with_those_who_may_see_them()
    {
        await ConnectAsync();
        var order = await SellAsync();
        await WriteAsync(order, new { name = "Lan Nguyen", address = "2 Hai Ba Trung", email = "lan@example.test" });
        // Whoever wants to be forgotten waits until the invoice does not need the name any more.
        Assert.Equal("invoice_open", (await _shop.PostAsync($"/api/online-orders/{order.Id}/remove-contact", new { })).ErrorCode);
        var cashier = await _shop.AddStaffAsync([Permission.Sell]);
        var seen = await cashier.Client.SendAsync(HttpMethod.Get, $"/api/orders/{order.Id}/invoices");
        Assert.DoesNotContain("Lan", seen.Body);
        Assert.DoesNotContain("Trung", seen.Body);
        await _shop.RunOutboxAsync();
        var id = (await InvoicesAsync(order)).Invoices[0].Id;
        Assert.Equal(HttpStatusCode.Forbidden, (await cashier.Client.SendAsync(HttpMethod.Get, $"/api/invoices/{id}/file")).Status);
        Assert.Equal("Lan Nguyen", (await InvoicesAsync(order)).Invoices[0].Buyer.Name);
    }

    /// <summary>The new order of an exchange has the same ID as the return, and still both need an invoice.</summary>
    [Fact]
    public async Task An_exchange_takes_goods_off_one_invoice_and_makes_another_one()
    {
        await ConnectAsync();
        await _shop.SetAsync("invoice-every-sale", true);
        await _shop.SetAsync("invoice-wait", 0);
        var order = await SellAsync(2);
        await _shop.RunOutboxAsync();
        var other = await _shop.AddBookAsync(price: 100_000, stock: 5);
        var id = Guid.NewGuid();
        var exchanged = await _shop.PostAsync("/api/exchanges", new
        {
            id, orderId = order.Id, returnedLines = new[] { new { orderLineId = order.Lines[0].Id, quantity = 1, condition = "Resellable" } }, lines = new[] { new { variantId = other, quantity = 1 } }, expectedDifference = 20_000,
        });
        Assert.True(exchanged.Status == HttpStatusCode.Created, exchanged.Body);
        await _shop.RunOutboxAsync();
        Assert.Equal([(InvoiceKind.Original, 160_000m), (InvoiceKind.Adjustment, 80_000m)], (await InvoicesAsync(order)).Invoices.Select(i => (i.Kind, i.Total)));
        Assert.Equal(100_000, Assert.Single((await InvoicesAsync(await _shop.GetOrderAsync(id))).Invoices).Total);
        Assert.Equal(3, Provider.Issued.Count);
        await _shop.CheckBooksAsync();
    }

    /// <summary>The counter and the worker, or two tills, want the first invoice of the same order.</summary>
    [Fact]
    public async Task Two_at_the_same_time_write_one_invoice()
    {
        await ConnectAsync();
        await _shop.SetAsync("invoice-every-sale", true);
        await _shop.SetAsync("invoice-wait", 0);
        var order = await SellAsync();
        var replies = await _shop.Database.OverlapAsync("LOCK TABLE invoices IN SHARE MODE",
            async () => (await WriteAsync(order, Company)).Status, async () => (await WriteAsync(order, null)).Status);
        Assert.Equal([HttpStatusCode.NoContent, HttpStatusCode.Conflict], replies.Order());
        await _shop.RunOutboxAsync();
        Assert.Single((await InvoicesAsync(order)).Invoices);
        Assert.Single(Provider.Issued);
    }

    [Fact]
    public async Task Nobody_reads_or_writes_invoices_of_another_location()
    {
        await ConnectAsync();
        var order = await SellAsync();
        await WriteAsync(order, Company);
        await _shop.RunOutboxAsync();
        var invoice = Assert.Single((await InvoicesAsync(order)).Invoices);
        var stranger = await _shop.AddStaffAsync([Permission.Sell, Permission.KeepBooks], locationId: await _shop.AddLocationAsync());
        foreach (var path in new[] { $"/api/orders/{order.Id}/invoices", $"/api/invoices/{invoice.Id}/file" })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await stranger.Client.SendAsync(HttpMethod.Get, path)).Status);
        }

        Assert.Equal(HttpStatusCode.NotFound, (await stranger.Client.SendAsync(HttpMethod.Post, $"/api/orders/{order.Id}/invoices/{invoice.Id}/replace", new { id = Guid.NewGuid() })).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await stranger.Client.SendAsync(HttpMethod.Get, "/api/invoices")).Status);
    }

    private static object Account(string password = SimulatedInvoices.Password, string userName = SimulatedInvoices.UserName, string series = "C26MAA", string form = "1/001") =>
        new { id = Guid.NewGuid(), provider = "viettel", environment = "Practice", userName, password, form, series };

    private async Task ConnectAsync(string series = "C26MAA", string password = SimulatedInvoices.Password, string form = "1/001")
    {
        await _shop.Owner.ConfirmAsync();
        var connected = await _shop.PostAsync("/api/invoices/account", Account(password, series: series, form: form));
        Assert.True(connected.Status == HttpStatusCode.NoContent, connected.Body);
    }

    private Task TaxBooksAsync() =>
        _shop.Owner.PublishAsync(new Change("productTypes", "book", new { name = "Book", taxRate = 10, attributes = new[] { new { key = "a1", name = "Author", kind = "Text", required = true } } }));

    private async Task<OrderResponse> SellAsync(int quantity = 1, decimal? discount = null)
    {
        var book = await _shop.AddBookAsync(stock: 10);
        var reply = await _shop.PostAsync("/api/counter-sales", new
        {
            id = Guid.NewGuid(), locationId = _shop.LocationId, expectedTotal = (80_000m * quantity) - (discount ?? 0), discount = discount is null ? null : new { amount = discount },
            lines = new[] { new { variantId = book, quantity } },
        });
        Assert.True(reply.Status == HttpStatusCode.Created, reply.Body);
        return reply.Read<OrderResponse>();
    }

    private Task<Reply> WriteAsync(OrderResponse order, object? buyer) => _shop.PostAsync($"/api/orders/{order.Id}/invoices", new { buyer });

    private Task<OrderInvoices> InvoicesAsync(OrderResponse order) => _shop.GetAsync<OrderInvoices>($"/api/orders/{order.Id}/invoices");

    private async Task LaterAsync(int minutes)
    {
        _shop.Factory.Clock.Skip(TimeSpan.FromMinutes(minutes));
        await _shop.RunOutboxAsync();
    }
}
