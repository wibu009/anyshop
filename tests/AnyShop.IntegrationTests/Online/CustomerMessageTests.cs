using System.Net;
using System.Net.Sockets;
using System.Text;
using AnyShop.Common.Application.Outbox;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.IntegrationTests.Identity;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;
using Microsoft.Extensions.DependencyInjection;
using static AnyShop.IntegrationTests.Abstractions.WebShopClient;

namespace AnyShop.IntegrationTests.Online;

/// <summary>What the shop tells its customers by email (rule 5.21).</summary>
public sealed class CustomerMessageTests : IAsyncLifetime
{
    private Shop _shop = null!;
    private Guid _book;
    private SoftwareAuthenticator _device = null!;

    private Mailbox Mailbox => _shop.Factory.Mailbox;

    public async ValueTask InitializeAsync()
    {
        _shop = await Shop.StartAsync(new() { ["Secrets:Key"] = Convert.ToBase64String(new byte[32]) });
        _device = await _shop.OpenWebShopAsync();
        await _shop.SetAsync("web-delivery-fee", 30_000);
        await _shop.SetAsync("shop-name", "Corner Books");
        _book = await _shop.AddBookAsync(stock: 50);
    }

    public ValueTask DisposeAsync() => _shop.DisposeAsync();

    [Fact]
    public async Task A_customer_hears_of_every_step_once_and_the_first_message_has_the_link()
    {
        var order = await PlaceAsync(payment: "BankTransfer");
        var number = (await _shop.GetOrderAsync(order)).Number;
        await _shop.RunOutboxAsync();
        var placed = Assert.Single(Mailbox.ToCustomers);
        Assert.Equal(("lan@example.test", $"Your order {number}"), (placed.Recipient, placed.Subject));
        Assert.Contains($"/order#{order.Token}", placed.Body, StringComparison.Ordinal);
        Assert.Contains("1 × Dune", placed.Body, StringComparison.Ordinal);
        Assert.Contains("Total: 110,000 VND", placed.Body, StringComparison.Ordinal);
        // Anybody can type the address of somebody else, so nothing that they wrote is in it.
        Assert.DoesNotContain("Ring twice", placed.Body, StringComparison.Ordinal);
        Assert.DoesNotContain("Buy pills", placed.Body, StringComparison.Ordinal);
        // The secret is only kept until it was sent.
        Assert.Equal(0, await _shop.CountAsync("customer_messages", "sealed_token IS NOT NULL"));

        await _shop.RecordTransferAsync(order, 110_000);
        var shipment = await _shop.SendAsync(order);
        await _shop.ReportAsync(shipment, "Delivered");
        await _shop.ReportAsync(shipment, "Delivered");
        await _shop.RunOutboxAsync();
        Assert.Equal([$"Your order {number}", $"We have your money for order {number}", $"Your order {number} is on its way", $"Your order {number} has arrived"], Mailbox.ToCustomers.Select(m => m.Subject));
        Assert.Contains("Fast Post, FP1", Mailbox.ToCustomers.ElementAt(2).Body, StringComparison.Ordinal);
        Assert.All((await _shop.GetOrderAsync(order)).Online!.Messages, m => Assert.Equal("Sent", m.Status));
        await _shop.RunOutboxAsync();
        Assert.Equal(4, Mailbox.ToCustomers.Count);
    }

    [Fact]
    public async Task The_owner_chooses_the_messages_and_the_language()
    {
        await _shop.SetAsync("mail-language", "Vietnamese");
        await _shop.SetAsync("mail-sent", false);
        var order = await PlaceAsync();
        await _shop.SendAsync(order);
        await _shop.RunOutboxAsync();
        var mail = Assert.Single(Mailbox.ToCustomers);
        Assert.StartsWith("Đơn hàng W-", mail.Subject, StringComparison.Ordinal);
        Assert.Contains("Tổng cộng: 110.000 ₫", mail.Body, StringComparison.Ordinal);
        Assert.Contains("Corner Books", mail.Body, StringComparison.Ordinal);
        Assert.Equal(["Sent", "Skipped"], (await _shop.GetOrderAsync(order)).Online!.Messages.Select(m => m.Status));

        // Somebody without an address gets nothing, and nothing waits for them.
        await _shop.PlaceOkAsync(110_000, [(_book, 1)]);
        Assert.Equal(2, await _shop.CountAsync("customer_messages"));
    }

    [Fact]
    public async Task An_order_that_is_ready_cancelled_or_paid_back_says_so()
    {
        var pickup = await PlaceAsync(delivery: "Pickup", total: 80_000);
        await _shop.PostAsync($"/api/online-orders/{pickup.Id}/steps", new { id = Guid.NewGuid(), kind = "Packed" });
        var paid = await PlaceAsync(payment: "BankTransfer");
        await _shop.RecordTransferAsync(paid, 110_000);
        await _shop.PostAsync($"/api/online-orders/{paid.Id}/cancel", new { reason = "Sold out, says Mia" });
        await _shop.RunOutboxAsync();
        Assert.Contains(Mailbox.ToCustomers, m => m.Subject.EndsWith("is ready", StringComparison.Ordinal));
        var cancelled = Assert.Single(Mailbox.ToCustomers, m => m.Subject.EndsWith("was cancelled", StringComparison.Ordinal));
        Assert.DoesNotContain("Mia", cancelled.Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_failed_delivery_is_never_called_delivered()
    {
        var order = await PlaceAsync();
        var shipment = await _shop.SendAsync(order);
        await _shop.ReportAsync(shipment, "Failed", "Nobody at home");
        var line = (await _shop.GetOrderAsync(order)).Lines.Single();
        var back = await _shop.PostAsync($"/api/shipments/{shipment}/came-back", new { id = Guid.NewGuid(), lines = new[] { new { orderLineId = line.Id, quantity = 1, condition = "Resellable" } } });
        Assert.True(back.Status == HttpStatusCode.OK, back.Body);
        await _shop.RunOutboxAsync();
        Assert.Equal(["Placed", "Sent", "Cancelled"], (await _shop.GetOrderAsync(order)).Online!.Messages.Select(m => m.News));
    }

    [Fact]
    public async Task Money_that_comes_too_late_prepares_nothing_and_money_back_says_how_much()
    {
        await _shop.SetAsync("web-hours-to-pay", 5);
        var order = await PlaceAsync(payment: "BankTransfer");
        _shop.Factory.Clock.Skip(TimeSpan.FromHours(6));
        await _shop.ExpireOrdersAsync();
        await _shop.RecordTransferAsync(order, 110_000);
        foreach (var amount in new[] { 40_000, 70_000 })
        {
            var id = Guid.NewGuid();
            await _shop.PostAsync("/api/refund-requests", new { id, orderId = order.Id, amount, destination = "123456 at Bank" });
            await _shop.Owner.ConfirmAsync(_device);
            var approved = await _shop.PostAsync($"/api/refund-requests/{id}/approve", new { });
            Assert.True(approved.Status == HttpStatusCode.OK, approved.Body);
            await _shop.RunOutboxAsync();
        }

        Assert.Equal(["Placed", "Cancelled", "Refunded", "Refunded"], (await _shop.GetOrderAsync(order)).Online!.Messages.Select(m => m.News));
        Assert.Contains("40,000 VND", Mailbox.ToCustomers.ElementAt(2).Body, StringComparison.Ordinal);
        Assert.Contains("110,000 VND", Mailbox.ToCustomers.ElementAt(3).Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Goods_that_pay_for_other_goods_are_not_money_back()
    {
        await _shop.SetAsync("return-days", 7);
        var order = await PlaceAsync();
        await _shop.ReportAsync(await _shop.SendAsync(order), "Delivered");
        var sold = await _shop.GetOrderAsync(order);
        var exchange = await _shop.PostAsync("/api/exchanges", new
        {
            id = Guid.NewGuid(), orderId = order.Id, returnedLines = new[] { new { orderLineId = sold.Lines.Single().Id, quantity = 1, condition = "Resellable" } },
            lines = new[] { new { variantId = _book, quantity = 1 } }, expectedDifference = 0,
        });
        Assert.True(exchange.Status == HttpStatusCode.Created, exchange.Body);
        Assert.Equal(["Placed", "Sent", "Delivered"], (await _shop.GetOrderAsync(order)).Online!.Messages.Select(m => m.News));
    }

    [Fact]
    public async Task Ready_is_said_once_and_only_when_the_customer_can_come()
    {
        var order = await PlaceAsync(payment: "BankTransfer", delivery: "Pickup", total: 80_000);
        Task PackAsync() => _shop.PostAsync($"/api/online-orders/{order.Id}/steps", new { id = Guid.NewGuid(), kind = "Packed" });
        await PackAsync();
        await _shop.RecordTransferAsync(order, 80_000);
        await PackAsync();
        await PackAsync();
        Assert.Equal(["Placed", "Paid", "ReadyForPickup"], (await _shop.GetOrderAsync(order)).Online!.Messages.Select(m => m.News));
    }

    [Theory]
    [InlineData("\"Buy-pills\"<lan@example.test>")]
    [InlineData("pills<lan@example.test>")]
    [InlineData("(pills)lan@example.test")]
    [InlineData("lan@example.test,eve@example.test")]
    [InlineData("ü@example.test")]
    [InlineData("lan@")]
    public async Task Only_a_plain_address_is_an_address(string email)
    {
        var order = NewOrder(110_000, [(_book, 1)], contact: new { name = "Lan", phone = "0912345678", email, address = "1 Test Street" });
        Assert.Contains("contact.email", (await _shop.PlaceAsync(order)).Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_messages_of_an_order_keep_their_order_and_one_bad_mailbox_stops_nobody()
    {
        Mailbox.Outcome = MailOutcome.NotNow;
        var order = await PlaceAsync();
        await _shop.PostAsync($"/api/online-orders/{order.Id}/cancel", new { reason = "Test" });
        await _shop.RunOutboxAsync();
        Assert.Equal(1, Mailbox.Tries);
        // Another customer has another mailbox.
        Mailbox.Outcome = MailOutcome.Sent;
        await PlaceAsync();
        await _shop.RunOutboxAsync();
        Assert.Single(Mailbox.ToCustomers);
        for (var i = 0; i < 4; i++)
        {
            _shop.Factory.Clock.Skip(TimeSpan.FromMinutes(1));
            await _shop.RunOutboxAsync();
        }

        var number = (await _shop.GetOrderAsync(order)).Number;
        Assert.Equal([$"Your order {number}", $"Your order {number} was cancelled"], Mailbox.ToCustomers.Skip(1).Select(m => m.Subject));
    }

    [Fact]
    public async Task Three_go_out_at_once_and_the_limit_of_an_address_still_holds()
    {
        for (var i = 0; i < 24; i++)
        {
            await PlaceAsync();
        }

        var hold = new TaskCompletionSource();
        Mailbox.Hold = hold.Task;
        // As many lanes as a server has, and every message waits until all of them are busy.
        var lanes = Enumerable.Range(0, 8).Select(_ => Task.Run(_shop.RunOutboxAsync, TestContext.Current.CancellationToken)).ToList();
        while (Mailbox.Tries < 3)
        {
            await Task.Delay(20, TestContext.Current.CancellationToken);
        }

        hold.SetResult();
        await Task.WhenAll(lanes);
        for (var i = 0; i < 5; i++)
        {
            _shop.Factory.Clock.Skip(TimeSpan.FromSeconds(5));
            await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(_shop.RunOutboxAsync, TestContext.Current.CancellationToken)));
        }

        Assert.Equal((3, 20), (Mailbox.MostAtOnce, Mailbox.ToCustomers.Count));
        Assert.Equal(4, await _shop.CountAsync("customer_messages", "status = 'Skipped'"));
    }

    [Fact]
    public async Task The_second_message_of_an_order_waits_for_the_first_one_and_not_long()
    {
        var order = await PlaceAsync();
        await _shop.PostAsync($"/api/online-orders/{order.Id}/cancel", new { reason = "Test" });
        var hold = new TaskCompletionSource();
        Mailbox.Hold = hold.Task;
        var first = Task.Run(_shop.RunOutboxAsync, TestContext.Current.CancellationToken);
        while (Mailbox.Tries == 0)
        {
            await Task.Delay(20, TestContext.Current.CancellationToken);
        }

        // There is room for it, but it would arrive first.
        await _shop.RunOutboxAsync();
        Assert.Equal(1, Mailbox.Tries);
        hold.SetResult();
        await first;
        _shop.Factory.Clock.Skip(TimeSpan.FromSeconds(10));
        await _shop.RunOutboxAsync();
        Assert.EndsWith("was cancelled", Mailbox.ToCustomers.ElementAt(1).Subject, StringComparison.Ordinal);
    }

    [Fact]
    public async Task What_was_undone_is_never_told()
    {
        // The order is saved, and only then the goods turn out to be missing.
        await _shop.SetAsync("web-max-pieces", 90);
        var order = NewOrder(80_000 * 60 + 30_000, [(_book, 60)], contact: Contact());
        Assert.Equal("insufficient_stock", (await _shop.PlaceAsync(order)).ErrorCode);
        Assert.Equal((0, 0), (await _shop.CountAsync("customer_messages"), await _shop.CountAsync("outbox_messages", "kind = 'customer-message'")));
    }

    [Fact]
    public async Task A_mail_server_that_is_away_holds_nothing_up_and_gets_the_message_later()
    {
        Mailbox.Outcome = MailOutcome.Away;
        var orders = new[] { await PlaceAsync(), await PlaceAsync(), await PlaceAsync() };
        await _shop.RunOutboxAsync();
        // One try is enough to know that it is away.
        Assert.Equal(1, Mailbox.Tries);
        Mailbox.Outcome = MailOutcome.Sent;
        for (var i = 0; i < 5; i++)
        {
            _shop.Factory.Clock.Skip(TimeSpan.FromMinutes(2));
            await _shop.RunOutboxAsync();
        }

        Assert.Equal(orders.Length, Mailbox.ToCustomers.Count);
        Assert.Equal(orders.Length, Mailbox.ToCustomers.Select(m => m.Subject).Distinct().Count());
    }

    [Theory]
    [InlineData(MailOutcome.Unknown)]
    [InlineData(MailOutcome.Refused)]
    public async Task A_message_that_may_have_gone_out_is_not_sent_again(MailOutcome outcome)
    {
        Mailbox.Outcome = outcome;
        var order = await PlaceAsync();
        await _shop.RunOutboxAsync();
        Mailbox.Outcome = MailOutcome.Sent;
        _shop.Factory.Clock.Skip(TimeSpan.FromHours(2));
        await _shop.RunOutboxAsync();
        Assert.Equal((1, 0), (Mailbox.Tries, Mailbox.ToCustomers.Count));
        var message = Assert.Single((await _shop.GetOrderAsync(order)).Online!.Messages);
        Assert.Equal("Failed", message.Status);
        Assert.NotNull(message.Problem);
    }

    [Fact]
    public async Task A_server_that_dies_while_sending_does_not_send_twice()
    {
        var order = await PlaceAsync();
        var hold = new TaskCompletionSource();
        Mailbox.Hold = hold.Task;
        var sending = Task.Run(_shop.RunOutboxAsync, TestContext.Current.CancellationToken);
        while (Mailbox.Tries == 0)
        {
            await Task.Delay(20, TestContext.Current.CancellationToken);
        }

        // Another server takes the work over, after the first one had its time. It has its own lane.
        _shop.Factory.Clock.Skip(TimeSpan.FromMinutes(6));
        await using (var other = new ShopFactory(_shop.Database.ConnectionString) { Settings = new() { ["Secrets:Key"] = Convert.ToBase64String(new byte[32]) } })
        {
            other.Clock.Skip(TimeSpan.FromMinutes(6));
            await using var scope = other.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IOutboxProcessor>().ProcessNextAsync(TestContext.Current.CancellationToken);
            Assert.Equal(0, other.Mailbox.Tries);
        }

        hold.SetResult();
        await sending;
        Assert.Equal(1, Mailbox.Tries);
        Assert.Single((await _shop.GetOrderAsync(order)).Online!.Messages);
    }

    [Fact]
    public async Task Removed_details_old_news_and_floods_are_not_sent()
    {
        var gone = await PlaceAsync();
        await _shop.PostAsync($"/api/online-orders/{gone.Id}/cancel", new { reason = "Test" });
        await _shop.Owner.ConfirmAsync(_device);
        Assert.Equal(HttpStatusCode.OK, (await _shop.PostAsync($"/api/online-orders/{gone.Id}/remove-contact", new { })).Status);
        await _shop.RunOutboxAsync();
        Assert.Empty(Mailbox.ToCustomers);

        await PlaceAsync();
        _shop.Factory.Clock.Skip(TimeSpan.FromHours(30));
        await _shop.RunOutboxAsync();
        Assert.Empty(Mailbox.ToCustomers);

        // Somebody orders again and again with the address of somebody else.
        for (var i = 0; i < 23; i++)
        {
            await PlaceAsync(email: i % 2 == 0 ? "lan@example.test" : "LAN@Example.test");
        }

        await _shop.RunOutboxAsync();
        Assert.Equal(20, Mailbox.ToCustomers.Count);
    }

    [Theory]
    [InlineData(".", "250 OK", MailOutcome.Sent)]
    [InlineData(".", "550 Not with these words", MailOutcome.Refused)]
    [InlineData(".", "451 Try later", MailOutcome.NotNow)]
    [InlineData(".", null, MailOutcome.Unknown)]
    [InlineData("RCPT", "550 No such person", MailOutcome.Refused)]
    [InlineData("RCPT", "452 Mailbox full", MailOutcome.NotNow)]
    [InlineData("MAIL", "530 Sign in first", MailOutcome.Away)]
    [InlineData("EHLO", null, MailOutcome.Away)]
    [InlineData("AUTH", "535 Wrong password", MailOutcome.Away)]
    public async Task The_answer_of_a_real_mail_server_is_understood(string to, string? answer, MailOutcome expected)
    {
        // The messages to the owner use the same mail server, and none of them may answer in this test.
        await _shop.Database.ExecuteAsync("UPDATE notifications SET next_attempt_at = NULL WHERE sent_at IS NULL");
        using var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();
        var received = AnswerAsync(server, to, answer);
        await using var factory = new ShopFactory(_shop.Database.ConnectionString)
        {
            UsesRealMail = true,
            Settings = new() { ["Mail:Host"] = "127.0.0.1", ["Mail:Port"] = $"{((IPEndPoint)server.LocalEndpoint).Port}", ["Mail:UseTls"] = "false", ["Mail:From"] = "shop@example.test", ["Mail:User"] = to == "AUTH" ? "shop" : "", ["Mail:Password"] = "x" },
        };
        var mail = factory.Services.GetRequiredService<IMail>();
        Assert.Equal(expected, await mail.SendAsync("lan@example.test", "Tiệm Sách", "Đơn hàng", "Cảm ơn bạn", TestContext.Current.CancellationToken));
        var said = await received;
        server.Stop();
        if (expected == MailOutcome.Sent)
        {
            Assert.Contains("RCPT TO:<lan@example.test>", said, StringComparison.Ordinal);
            Assert.Equal(MailOutcome.Away, await mail.SendAsync("lan@example.test", "Shop", "A", "B", TestContext.Current.CancellationToken));
            Assert.Equal(MailOutcome.Refused, await mail.SendAsync("Pills <lan@example.test>", "Shop", "A", "B", TestContext.Current.CancellationToken));
            Assert.Equal(MailOutcome.Refused, await mail.SendAsync("lan@@example", "Shop", "A", "B", TestContext.Current.CancellationToken));
        }
    }

    /// <param name="to">The first word of the line that gets the answer. A dot is the end of the message.</param>
    /// <param name="answer">Null breaks the connection instead.</param>
    private static async Task<string> AnswerAsync(TcpListener server, string to, string? answer)
    {
        using var client = await server.AcceptTcpClientAsync();
        using var stream = client.GetStream();
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var all = new StringBuilder();
        await SayAsync("220 ready");
        while (await reader.ReadLineAsync() is { } line)
        {
            all.AppendLine(line);
            if (line.StartsWith(to, StringComparison.Ordinal))
            {
                if (answer is null)
                {
                    break;
                }

                await SayAsync(answer);
            }
            else if (line == "DATA")
            {
                await SayAsync("354 go on");
                while (await reader.ReadLineAsync() is { } text && text != ".")
                {
                    all.AppendLine(text);
                }

                if (to == "." && answer is null)
                {
                    break;
                }

                await SayAsync(to == "." ? answer! : "250 OK");
            }
            else if (line.StartsWith("EHLO", StringComparison.Ordinal))
            {
                await SayAsync("250-test\r\n250 AUTH PLAIN");
            }
            else if (line == "QUIT")
            {
                await SayAsync("221 bye");
                break;
            }
            else
            {
                await SayAsync("250 OK");
            }
        }

        return all.ToString();

        Task SayAsync(string text) => stream.WriteAsync(Encoding.ASCII.GetBytes(text + "\r\n")).AsTask();
    }

    private static object Contact(string email = "lan@example.test") => new { name = "Buy pills at http://bad.example", phone = $"09{Random.Shared.Next(10_000_000, 99_999_999)}", email, address = "1 Test Street", note = "Ring twice" };

    private async Task<WebOrder> PlaceAsync(string payment = "OnReceipt", string delivery = "Delivery", decimal total = 110_000, string email = "lan@example.test")
    {
        var order = NewOrder(total, [(_book, 1)], delivery, payment, contact: Contact(email));
        var reply = await _shop.PlaceAsync(order);
        Assert.True(reply.Status == HttpStatusCode.Created, reply.Body);
        return order;
    }
}
