using System.Net;
using System.Net.Sockets;
using System.Text;
using AnyShop.Common.Application.Outbox;
using AnyShop.IntegrationTests.Abstractions;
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

    private Mailbox Mailbox => _shop.Factory.Mailbox;

    public async ValueTask InitializeAsync()
    {
        _shop = await Shop.StartAsync(new() { ["Secrets:Key"] = Convert.ToBase64String(new byte[32]) });
        await _shop.OpenWebShopAsync();
        await _shop.SetAsync("web-delivery-fee", 30_000);
        await _shop.SetAsync("shop-name", "Corner Books");
        _book = await _shop.AddBookAsync(stock: 50);
        Mailbox.Mails.Clear();
    }

    public ValueTask DisposeAsync() => _shop.DisposeAsync();

    [Fact]
    public async Task A_customer_hears_of_every_step_once_and_the_first_message_has_the_link()
    {
        var order = await PlaceAsync(payment: "BankTransfer");
        var number = (await _shop.GetOrderAsync(order)).Number;
        await _shop.RunOutboxAsync();
        var placed = Assert.Single(Mailbox.Mails);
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
        Assert.Equal([$"Your order {number}", $"We have your money for order {number}", $"Your order {number} is on its way", $"Your order {number} has arrived"], Mailbox.Mails.Select(m => m.Subject));
        Assert.Contains("Fast Post, FP1", Mailbox.Mails.ElementAt(2).Body, StringComparison.Ordinal);
        Assert.All((await _shop.GetOrderAsync(order)).Online!.Messages, m => Assert.Equal("Sent", m.Status));
        await _shop.RunOutboxAsync();
        Assert.Equal(4, Mailbox.Mails.Count);
    }

    [Fact]
    public async Task The_owner_chooses_the_messages_and_the_language()
    {
        await _shop.SetAsync("mail-language", "Vietnamese");
        await _shop.SetAsync("mail-sent", false);
        var order = await PlaceAsync();
        await _shop.SendAsync(order);
        await _shop.RunOutboxAsync();
        var mail = Assert.Single(Mailbox.Mails);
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
        Assert.Contains(Mailbox.Mails, m => m.Subject.EndsWith("is ready", StringComparison.Ordinal));
        var cancelled = Assert.Single(Mailbox.Mails, m => m.Subject.EndsWith("was cancelled", StringComparison.Ordinal));
        Assert.DoesNotContain("Mia", cancelled.Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task What_was_undone_is_never_told()
    {
        var order = NewOrder(1, [(_book, 1)], contact: Contact());
        Assert.Equal("total_changed", (await _shop.PlaceAsync(order)).ErrorCode);
        Assert.Equal((0, 0), (await _shop.CountAsync("customer_messages"), await _shop.CountAsync("outbox_messages", "kind = 'customer-message'")));
    }

    [Fact]
    public async Task A_mail_server_that_is_away_holds_nothing_up_and_gets_the_message_later()
    {
        Mailbox.Outcome = MailOutcome.NotNow;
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

        Assert.Equal(orders.Length, Mailbox.Mails.Count);
        Assert.Equal(orders.Length, Mailbox.Mails.Select(m => m.Subject).Distinct().Count());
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
        Assert.Equal((1, 0), (Mailbox.Tries, Mailbox.Mails.Count));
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
        await _shop.Owner.ConfirmAsync();
        Assert.Equal(HttpStatusCode.OK, (await _shop.PostAsync($"/api/online-orders/{gone.Id}/remove-contact", new { })).Status);
        await _shop.RunOutboxAsync();
        Assert.Empty(Mailbox.Mails);

        await PlaceAsync();
        _shop.Factory.Clock.Skip(TimeSpan.FromHours(30));
        await _shop.RunOutboxAsync();
        Assert.Empty(Mailbox.Mails);

        // Somebody orders again and again with the address of somebody else.
        for (var i = 0; i < 23; i++)
        {
            await PlaceAsync();
        }

        await _shop.RunOutboxAsync();
        Assert.Equal(20, Mailbox.Mails.Count);
    }

    [Theory]
    [InlineData("250 OK", MailOutcome.Sent)]
    [InlineData("550 No such person", MailOutcome.Refused)]
    [InlineData("451 Try later", MailOutcome.NotNow)]
    [InlineData(null, MailOutcome.Unknown)]
    public async Task The_answer_of_a_real_mail_server_is_understood(string? answer, MailOutcome expected)
    {
        // The messages to the owner use the same mail server, and none of them may answer in this test.
        await _shop.Database.ExecuteAsync("UPDATE notifications SET next_attempt_at = NULL WHERE sent_at IS NULL");
        using var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();
        var received = AnswerAsync(server, answer);
        await using var factory = new ShopFactory(_shop.Database.ConnectionString)
        {
            UsesRealMail = true,
            Settings = new() { ["Mail:Host"] = "127.0.0.1", ["Mail:Port"] = $"{((IPEndPoint)server.LocalEndpoint).Port}", ["Mail:UseTls"] = "false", ["Mail:From"] = "shop@example.test" },
        };
        var mail = factory.Services.GetRequiredService<IMail>();
        Assert.Equal(expected, await mail.SendAsync("lan@example.test", "Tiệm Sách", "Đơn hàng", "Cảm ơn bạn", TestContext.Current.CancellationToken));
        Assert.Contains("RCPT TO:<lan@example.test>", await received, StringComparison.Ordinal);
        server.Stop();
        if (expected == MailOutcome.Sent)
        {
            Assert.Equal(MailOutcome.NotNow, await mail.SendAsync("lan@example.test", "Shop", "A", "B", TestContext.Current.CancellationToken));
            Assert.Equal(MailOutcome.Refused, await mail.SendAsync("lan@@example", "Shop", "A", "B", TestContext.Current.CancellationToken));
        }
    }

    /// <param name="answer">To the whole message. Null breaks the connection instead.</param>
    private static async Task<string> AnswerAsync(TcpListener server, string? answer)
    {
        using var client = await server.AcceptTcpClientAsync();
        using var stream = client.GetStream();
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var all = new StringBuilder();
        await SayAsync("220 ready");
        while (await reader.ReadLineAsync() is { } line)
        {
            all.AppendLine(line);
            if (line == "DATA")
            {
                await SayAsync("354 go on");
                while (await reader.ReadLineAsync() is { } text && text != ".")
                {
                    all.AppendLine(text);
                }

                if (answer is null)
                {
                    break;
                }

                await SayAsync(answer);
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

    private static object Contact() => new { name = "Buy pills at http://bad.example", phone = $"09{Random.Shared.Next(10_000_000, 99_999_999)}", email = "lan@example.test", address = "1 Test Street", note = "Ring twice" };

    private async Task<WebOrder> PlaceAsync(string payment = "OnReceipt", string delivery = "Delivery", decimal total = 110_000)
    {
        var order = NewOrder(total, [(_book, 1)], delivery, payment, contact: Contact());
        var reply = await _shop.PlaceAsync(order);
        Assert.True(reply.Status == HttpStatusCode.Created, reply.Body);
        return order;
    }
}
