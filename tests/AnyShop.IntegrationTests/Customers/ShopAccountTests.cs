using System.Net;
using System.Text.Json;
using AnyShop.Common.Application.Access;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Catalog.Application.Products;
using AnyShop.Modules.Identity.Application.Accounts;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Orders.Application.Accounts;
using AnyShop.Modules.Orders.Application.Customers;
using AnyShop.Modules.Orders.Application.Online.QuoteCart;
using AnyShop.Modules.Orders.Application.Online.TrackOrder;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.IntegrationTests.Customers;

/// <summary>Customers who sign in to the web shop (rule 10.12).</summary>
public sealed class ShopAccountTests : IAsyncLifetime
{
    private const string Email = "lan@example.test";
    private Shop _shop = null!;
    private Guid _book;
    private HttpClient _browser = null!;

    public async ValueTask InitializeAsync()
    {
        _shop = await Shop.StartAsync();
        _book = await _shop.AddBookAsync(price: 100_000, stock: 50);
        await _shop.OpenWebShopAsync(withBankAccount: false);
        await _shop.Database.ExecuteAsync("UPDATE products SET is_online = true");
        await _shop.SetAsync("web-accounts", true);
        _browser = _shop.Factory.CreateBrowser();
    }

    public ValueTask DisposeAsync() => _shop.DisposeAsync();

    [Fact]
    public async Task A_code_signs_in_once_and_nobody_learns_who_has_an_account()
    {
        Assert.Null(await AccountAsync(_browser));
        var code = await AskAsync(_browser, " Lan@Example.test ");
        Assert.Contains("\"code\"", (await SignInAsync(_browser, Email, code == "000000" ? "000001" : "000000")).Body);
        Assert.Equal(HttpStatusCode.NoContent, (await SignInAsync(_browser, Email, $"{code[..3]} {code[3..]}")).Status);
        Assert.Equal(Email, (await AccountAsync(_browser))!.Email);
        // The code is used up, and the first of two codes does not work any more.
        Assert.Equal(HttpStatusCode.BadRequest, (await SignInAsync(_shop.Factory.CreateBrowser(), Email, code)).Status);
        var first = await AskAsync(_browser);
        var second = await AskAsync(_browser);
        Assert.Equal(HttpStatusCode.BadRequest, first == second ? HttpStatusCode.BadRequest : (await SignInAsync(_shop.Factory.CreateBrowser(), Email, first)).Status);
        // A code is for one address, and only for ten minutes.
        Assert.Equal(HttpStatusCode.BadRequest, (await SignInAsync(_shop.Factory.CreateBrowser(), "minh@example.test", second)).Status);
        _shop.Factory.Clock.Skip(TimeSpan.FromMinutes(11));
        Assert.Equal(HttpStatusCode.BadRequest, (await SignInAsync(_shop.Factory.CreateBrowser(), Email, second)).Status);

        // The same answer for an address with an account and one without.
        var known = await PostAsync(_browser, "account/code", new { email = Email });
        var unknown = await PostAsync(_browser, "account/code", new { email = "nobody@example.test" });
        Assert.Equal((known.Status, known.Body), (unknown.Status, unknown.Body));

        // Signing out ends it on the server too, so a copy of the cookie is worth nothing. So does the end of the time.
        Assert.Equal(0, await _shop.Database.QueryAsync<long>("SELECT count(*) FROM shop_account_sessions WHERE length(secret_hash) <> 64"));
        Assert.Equal(HttpStatusCode.NoContent, (await PostAsync(_browser, "account/sign-out", new { })).Status);
        Assert.Null(await AccountAsync(_browser));
        Assert.Equal(0, await _shop.Database.QueryAsync<long>("SELECT count(*) FROM shop_account_sessions"));
        _shop.Factory.Clock.Skip(TimeSpan.FromHours(1));
        await SignInAsync(_browser);
        // One device ends all others, for example because a phone is lost.
        var lost = _shop.Factory.CreateBrowser();
        await SignInAsync(lost);
        Assert.Equal(HttpStatusCode.NoContent, (await PostAsync(_browser, "account/sign-out", new { isEverywhere = true })).Status);
        Assert.Null(await AccountAsync(lost));
        await SignInAsync(_browser);
        _shop.Factory.Clock.Skip(TimeSpan.FromDays(91));
        Assert.Null(await AccountAsync(_browser));
        Assert.Equal("signed_out", (await PostAsync(_browser, "account/profile", new { name = "Lan" })).ErrorCode);
    }

    [Fact]
    public async Task Guessing_and_flooding_stop()
    {
        var code = await AskAsync(_browser);
        var wrong = code == "111111" ? "222222" : "111111";
        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await SignInAsync(_browser, Email, wrong)).Status);
        }

        // Not even with the right one.
        Assert.Equal("too_many_tries", (await SignInAsync(_browser, Email, code)).ErrorCode);
        for (var i = 0; i < 4; i++)
        {
            await AskAsync(_browser);
        }

        var mails = _shop.Factory.Mailbox.ToCustomers.Count;
        Assert.Equal("too_many_codes", (await PostAsync(_browser, "account/code", new { email = Email })).ErrorCode);
        Assert.Equal(mails, _shop.Factory.Mailbox.ToCustomers.Count);
        // Somebody else is not in the way, until this network has asked for too many.
        for (var i = 0; i < 14; i++)
        {
            await AskAsync(_browser, $"minh{i}@example.test");
        }

        Assert.Equal("too_many_codes", (await PostAsync(_browser, "account/code", new { email = "one.more@example.test" })).ErrorCode);
    }

    [Fact]
    public async Task A_shop_without_accounts_or_mail_says_so()
    {
        Assert.True((await _shop.GetAsync<JsonElement>("/api/web-shop")).GetProperty("hasAccounts").GetBoolean());
        _shop.Factory.Mailbox.Outcome = MailOutcome.Away;
        Assert.Equal("mail_away", (await PostAsync(_browser, "account/code", new { email = Email })).ErrorCode);
        // Whether an address exists is not for strangers.
        _shop.Factory.Mailbox.Outcome = MailOutcome.Refused;
        Assert.Equal(HttpStatusCode.NoContent, (await PostAsync(_browser, "account/code", new { email = Email })).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(_browser, "account/code", new { email = "a@b, c@d" })).Status);
        _shop.Factory.Mailbox.Outcome = MailOutcome.Sent;
        await SignInAsync(_browser);
        await _shop.SetAsync("web-accounts", false);
        // Whoever is signed in is not any more, until the owner turns it on again.
        Assert.Null(await AccountAsync(_browser));
        Assert.Equal("signed_out", (await PostAsync(_browser, "account/card", new { })).ErrorCode);
        Assert.Equal("accounts_off", (await PostAsync(_browser, "account/code", new { email = Email })).ErrorCode);
        Assert.Equal("accounts_off", (await SignInAsync(_browser, Email, "123456")).ErrorCode);
        Assert.False((await _shop.GetAsync<JsonElement>("/api/web-shop")).GetProperty("hasAccounts").GetBoolean());
    }

    /// <summary>Two browsers use the same code at the same moment, and only one gets in.</summary>
    [Fact]
    public async Task One_code_is_one_sign_in()
    {
        var code = await AskAsync(_browser);
        var others = new[] { _shop.Factory.CreateBrowser(), _shop.Factory.CreateBrowser() };
        var replies = await _shop.Database.OverlapAsync("LOCK TABLE shop_accounts IN ACCESS EXCLUSIVE MODE", () => SignInAsync(others[0], Email, code), () => SignInAsync(others[1], Email, code));
        Assert.Equal([HttpStatusCode.NoContent, HttpStatusCode.BadRequest], replies.Select(r => r.Status).Order());
        Assert.Equal(1, await _shop.Database.QueryAsync<long>("SELECT count(*) FROM shop_accounts"));
    }

    [Fact]
    public async Task Orders_belong_to_whoever_was_signed_in_or_has_the_link()
    {
        var before = await _shop.PlaceOkAsync(100_000, [(_book, 1)], "Pickup");
        await SignInAsync(_browser);
        var during = WebShopClient.NewOrder(100_000, [(_book, 1)], "Pickup");
        Assert.Equal(HttpStatusCode.Created, (await PostAsync(_browser, "orders", during.Body)).Status);
        var number = Assert.Single((await AccountAsync(_browser))!.Orders).Number;

        // Another person sees nothing of it, and cannot open or take it.
        var other = _shop.Factory.CreateBrowser();
        await SignInAsync(other, "minh@example.test");
        Assert.Empty((await AccountAsync(other))!.Orders);
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(other, "account/open", new { number, trackingToken = WebShopClient.NewToken() })).Status);
        Assert.Equal("order_taken", (await PostAsync(other, "account/claim", new { during.Token })).ErrorCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(other, "account/claim", new { token = WebShopClient.NewToken() })).Status);

        // The order from before comes with its link. Claiming it twice changes nothing.
        Assert.True((await TrackAsync(_browser, before.Token)).IsClaimable);
        Assert.False((await _shop.TrackAsync(before)).IsClaimable);
        Assert.Equal(HttpStatusCode.NoContent, (await PostAsync(_browser, "account/claim", new { before.Token })).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await PostAsync(_browser, "account/claim", new { before.Token })).Status);
        Assert.Equal(2, (await AccountAsync(_browser))!.Orders.Count);

        // On a new device, the account opens the order again. The first link keeps working, and the new one can cancel too.
        var token = WebShopClient.NewToken();
        Assert.Equal(HttpStatusCode.NoContent, (await PostAsync(_browser, "account/open", new { number, trackingToken = token })).Status);
        Assert.Equal(number, (await TrackAsync(other, token)).Number);
        Assert.Equal(number, (await _shop.TrackAsync(during)).Number);
        // A second device does not end the link of the first one.
        Assert.Equal(HttpStatusCode.NoContent, (await PostAsync(_browser, "account/open", new { number, trackingToken = WebShopClient.NewToken() })).Status);
        Assert.Equal(number, (await TrackAsync(other, token)).Number);
        Assert.True((await PostAsync(_browser, "orders/cancel", new { token })).Status < HttpStatusCode.BadRequest);
        Assert.Equal("Cancelled", (await _shop.TrackAsync(during)).Stage);

        // Without the account, its orders belong to nobody and stay.
        Assert.Equal(HttpStatusCode.NoContent, (await PostAsync(_browser, "account/remove", new { })).Status);
        Assert.Null(await AccountAsync(_browser));
        Assert.Equal(2, await _shop.Database.QueryAsync<long>("SELECT count(*) FROM orders WHERE account_id IS NULL"));
        await _shop.CheckBooksAsync();
    }

    /// <summary>Somebody deletes their account on the phone while the order from the computer is on its way.</summary>
    [Fact]
    public async Task An_order_and_the_end_of_its_account_at_the_same_moment()
    {
        await SignInAsync(_browser);
        // The account is gone already, and its sessions follow in the same transaction.
        var replies = await _shop.Database.OverlapInOrderAsync("SELECT 1 FROM shop_account_sessions FOR UPDATE", () => PostAsync(_browser, "account/remove", new { }), () => PostAsync(_browser, "orders", WebShopClient.NewOrder(100_000, [(_book, 1)], "Pickup").Body));
        Assert.Equal([HttpStatusCode.NoContent, HttpStatusCode.Created], replies.Select(r => r.Status));
        Assert.Equal(1, await _shop.Database.QueryAsync<long>("SELECT count(*) FROM orders WHERE account_id IS NULL"));
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task An_account_remembers_addresses_and_products()
    {
        await SignInAsync(_browser);
        var (address, product) = (Guid.NewGuid(), (await _shop.GetAsync<List<ProductResponse>>("/api/products")).Single().Id);
        object Address(Guid id, string street = "1 Test Street", string phone = "0912345678") => new { id, name = "Lan", phone, street };
        Assert.Contains("\"phone\"", (await PostAsync(_browser, "account/addresses", Address(address, phone: "12"))).Body);
        Assert.Equal(HttpStatusCode.NoContent, (await PostAsync(_browser, "account/addresses", Address(address))).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await PostAsync(_browser, "account/addresses", Address(address, "2 Test Street"))).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(_browser, "account/addresses", new { id = Guid.NewGuid(), name = "Lan", phone = "0912345678", street = "1", ward = "Nowhere", province = "Nothing" })).Status);
        for (var i = 0; i < 9; i++)
        {
            Assert.Equal(HttpStatusCode.NoContent, (await PostAsync(_browser, "account/addresses", Address(Guid.NewGuid()))).Status);
        }

        Assert.Equal("too_many_addresses", (await PostAsync(_browser, "account/addresses", Address(Guid.NewGuid()))).ErrorCode);
        Assert.Contains("\"phone\"", (await PostAsync(_browser, "account/profile", new { name = "Lan", phone = "x" })).Body);
        Assert.Equal(HttpStatusCode.NoContent, (await PostAsync(_browser, "account/profile", new { name = "Lan", phone = "0912345678" })).Status);
        // A made-up product is simply not remembered, and one twice is one.
        Assert.Equal(HttpStatusCode.NoContent, (await PostAsync(_browser, "account/wishes", new { add = new[] { product, product, Guid.NewGuid() } })).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await PostAsync(_browser, "account/wishes", new { add = new[] { product } })).Status);
        var account = (await AccountAsync(_browser))!;
        Assert.Equal(("Lan", "0912345678", 10, 1), (account.Name, account.Phone, account.Addresses.Count, account.Wishes.Count));
        Assert.Equal("2 Test Street", account.Addresses.Single(a => a.Id == address).Street);
        var found = await _shop.GetAsync<JsonElement>($"/api/web-shop/products?product={product}&product={Guid.NewGuid()}");
        Assert.Equal((1, product), (found.GetProperty("total").GetInt32(), found.GetProperty("products")[0].GetProperty("id").GetGuid()));

        await PostAsync(_browser, "account/addresses/remove", new { id = address });
        await PostAsync(_browser, "account/wishes", new { remove = new[] { product } });
        account = (await AccountAsync(_browser))!;
        Assert.Equal((9, 0), (account.Addresses.Count, account.Wishes.Count));
    }

    /// <summary>Two changes at the same moment, and none of them gets lost.</summary>
    [Fact]
    public async Task Two_devices_change_the_same_account()
    {
        await SignInAsync(_browser);
        object Address() => new { id = Guid.NewGuid(), name = "Lan", phone = "0912345678", street = "1 Test Street" };
        var replies = await _shop.Database.OverlapAsync("SELECT 1 FROM shop_accounts FOR UPDATE", () => PostAsync(_browser, "account/addresses", Address()), () => PostAsync(_browser, "account/addresses", Address()));
        Assert.All(replies, r => Assert.Equal(HttpStatusCode.NoContent, r.Status));
        Assert.Equal(2, (await AccountAsync(_browser))!.Addresses.Count);
    }

    [Fact]
    public async Task The_counter_connects_an_account_with_a_code()
    {
        var (group, minh, other) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        await _shop.Owner.SendAsync(HttpMethod.Put, $"/api/customer-groups/{group}", new { name = "Resellers", percent = 10 });
        foreach (var (id, phone) in new[] { (minh, "0912345678"), (other, "0912345679") })
        {
            Assert.True((await _shop.Owner.SendAsync(HttpMethod.Put, $"/api/customers/{id}", new { name = "Minh", phone, groupId = group })).Status < HttpStatusCode.BadRequest);
        }

        var sale = new { id = Guid.NewGuid(), locationId = _shop.LocationId, expectedTotal = 90_000, customerId = minh, lines = new[] { new { variantId = _book, quantity = 1 } } };
        Assert.Equal(HttpStatusCode.Created, (await _shop.PostAsync("/api/counter-sales", sale)).Status);
        await SignInAsync(_browser);
        object cart = new { lines = new[] { new { variantId = _book, quantity = 1 } }, delivery = "Pickup" };
        async Task<decimal> TotalAsync(HttpClient client) => (await PostAsync(client, "cart", cart)).Read<CartResponse>().Total;
        Assert.Equal(100_000, await TotalAsync(_browser));

        // Whoever only sells could give the prices of a customer to their own account.
        var cashier = (await _shop.AddStaffAsync([Permission.Sell])).Client;
        Assert.Equal(HttpStatusCode.Forbidden, (await cashier.SendAsync(HttpMethod.Post, $"/api/customers/{minh}/account", new { code = await CardAsync(_browser) })).Status);
        Task<Reply> ConnectAsync(Guid customer, string code) => _shop.PostAsync($"/api/customers/{customer}/account", new { code });
        Assert.Equal(HttpStatusCode.BadRequest, (await ConnectAsync(minh, "ABCDEFGH")).Status);
        var code = await CardAsync(_browser);
        Assert.Equal(HttpStatusCode.NoContent, (await ConnectAsync(minh, $"{code[..4]} {code[4..].ToLowerInvariant()}")).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await ConnectAsync(minh, code)).Status);

        // The purchase at the counter is there, and the web shop has the prices of the group for this browser alone.
        var account = (await AccountAsync(_browser))!;
        Assert.Equal(("Resellers", 0m, false), (account.Customer!.Group, account.Customer.Due, Assert.Single(account.Orders).IsOnline));
        Assert.Equal((90_000m, 100_000m), (await TotalAsync(_browser), await TotalAsync(_shop.Factory.CreateBrowser())));
        var order = WebShopClient.NewOrder(90_000, [(_book, 1)], "Pickup", phone: "0987654321");
        Assert.Equal(HttpStatusCode.Created, (await PostAsync(_browser, "orders", order.Body)).Status);
        await _shop.PostAsync($"/api/online-orders/{order.Id}/hand-over", new { expectedAmount = 90_000 });
        // Something else for the same person has the same prices again.
        var change = await _shop.PostAsync("/api/exchanges/quote", new
        {
            orderId = order.Id, returnedLines = new[] { new { orderLineId = (await _shop.GetOrderAsync(order)).Lines[0].Id, quantity = 1, condition = "Resellable" } }, lines = new[] { new { variantId = _book, quantity = 1 } },
        });
        Assert.Equal("0", change.Read<JsonElement>().GetProperty("difference").GetString());

        // One account is one customer, and one customer has one account. Nobody loses theirs without a word.
        Assert.Equal("already_connected", (await ConnectAsync(other, await CardAsync(_browser))).ErrorCode);
        var second = _shop.Factory.CreateBrowser();
        await SignInAsync(second, "minh.new@example.test");
        Assert.Equal("has_other_account", (await ConnectAsync(minh, await CardAsync(second))).ErrorCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await cashier.SendAsync(HttpMethod.Post, $"/api/customers/{minh}/account/remove", new { })).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync($"/api/customers/{minh}/account/remove", new { })).Status);
        Assert.Null((await AccountAsync(_browser))!.Customer);
        Assert.Equal(100_000, await TotalAsync(_browser));
        Assert.Equal(HttpStatusCode.NoContent, (await ConnectAsync(other, await CardAsync(second))).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await ConnectAsync(minh, await CardAsync(_browser))).Status);
        Assert.Equal(Email, (await _shop.GetAsync<CustomerHistory>($"/api/customers/{minh}")).AccountEmail);

        // Whoever asks to be forgotten loses the account too.
        await _shop.Owner.ConfirmAsync();
        var removed = await _shop.PostAsync($"/api/customers/{minh}/remove", new { });
        Assert.True(removed.Status < HttpStatusCode.BadRequest, removed.Body);
        Assert.Null(await AccountAsync(_browser));
        Assert.Equal(1, await _shop.Database.QueryAsync<long>("SELECT count(*) FROM shop_accounts"));
        // Also what the account ordered with another phone number.
        Assert.Equal(1, await _shop.Database.QueryAsync<long>($"SELECT count(*) FROM order_contacts WHERE order_id = '{order.Id}' AND removed_at IS NOT NULL"));
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(second, "account/claim", new { order.Token })).Status);
        await _shop.CheckBooksAsync();
    }

    /// <summary>The customer of AI agents has a public code, so it only exists while the owner of the computer wants it.</summary>
    [Fact]
    public async Task The_customer_of_ai_agents_stops_with_its_setting()
    {
        async Task<bool> WorksAsync(HttpClient browser) => (await SignInAsync(browser, AiAgentAccounts.CustomerEmail, AiAgentAccounts.CustomerCode)).Status == HttpStatusCode.NoContent;
        Assert.False(await WorksAsync(_browser));
        await using var development = new ShopFactory(_shop.Database.ConnectionString) { EnvironmentName = "Development", Settings = new() { [AiAgentAccounts.Setting] = "true" } };
        var agent = development.CreateBrowser();
        Assert.Equal(HttpStatusCode.NoContent, (await PostAsync(agent, "account/code", new { email = AiAgentAccounts.CustomerEmail })).Status);
        Assert.Empty(development.Mailbox.ToCustomers);
        // The code is for this address alone.
        await AskAsync(_browser);
        Assert.Equal(HttpStatusCode.BadRequest, (await SignInAsync(agent, Email, AiAgentAccounts.CustomerCode)).Status);
        Assert.True(await WorksAsync(agent));
        Assert.Equal(AiAgentAccounts.CustomerEmail, (await AccountAsync(agent))!.Email);

        // The same cookie at a server without the setting is worth nothing.
        await _shop.Database.ExecuteAsync("UPDATE shop_account_sessions SET secret_hash = encode(sha256('a-secret-that-is-long-enough'), 'hex')");
        async Task<string> AskWithCookieAsync(HttpClient browser)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/api/web-shop/account");
            request.Headers.Add("Cookie", "anyshop.visitor=a-secret-that-is-long-enough");
            using var answer = await browser.SendAsync(request);
            return await answer.Content.ReadAsStringAsync();
        }

        Assert.Contains(AiAgentAccounts.CustomerEmail, await AskWithCookieAsync(development.CreateBrowser()));
        Assert.Contains("\"account\":null", await AskWithCookieAsync(_shop.Factory.CreateBrowser()));
        Assert.False(await WorksAsync(_browser));
    }

    private static Task<Reply> PostAsync(HttpClient browser, string path, object body) => browser.SendAsync(HttpMethod.Post, $"/api/web-shop/{path}", body);

    private static async Task<ShopAccountResponse?> AccountAsync(HttpClient browser) => (await browser.SendAsync(HttpMethod.Get, "/api/web-shop/account")).Read<ShopAccountState>().Account;

    private static async Task<TrackedOrderResponse> TrackAsync(HttpClient browser, string token) => (await PostAsync(browser, "orders/track", new { token })).Read<TrackedOrderResponse>();

    private static async Task<string> CardAsync(HttpClient browser) => (await PostAsync(browser, "account/card", new { })).Read<string>();

    private static Task<Reply> SignInAsync(HttpClient browser, string email, string code) => PostAsync(browser, "account/sign-in", new { email, code });

    private async Task<string> AskAsync(HttpClient browser, string email = Email)
    {
        var reply = await PostAsync(browser, "account/code", new { email });
        Assert.True(reply.Status == HttpStatusCode.NoContent, reply.Body);
        var mail = _shop.Factory.Mailbox.ToCustomers.Last();
        Assert.Equal(email.Trim().ToLowerInvariant(), mail.Recipient);
        return mail.Subject[..6];
    }

    private async Task SignInAsync(HttpClient browser, string email = Email)
    {
        var reply = await SignInAsync(browser, email, await AskAsync(browser, email));
        Assert.True(reply.Status == HttpStatusCode.NoContent, reply.Body);
    }
}
