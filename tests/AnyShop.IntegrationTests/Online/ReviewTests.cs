using System.Net;
using System.Text.Json;
using AnyShop.Common.Application.Access;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Catalog.Application.Products;
using AnyShop.Modules.Orders.Application.Online.TrackOrder;
using AnyShop.Modules.Orders.Application.Reviews;

namespace AnyShop.IntegrationTests.Online;

/// <summary>What customers write about products (rule 10.13).</summary>
public sealed class ReviewTests : IAsyncLifetime
{
    private Shop _shop = null!;
    private Guid _book;
    private Guid _product;
    private string _slug = null!;

    public async ValueTask InitializeAsync()
    {
        _shop = await Shop.StartAsync();
        _book = await _shop.AddBookAsync(price: 100_000, stock: 50);
        await _shop.OpenWebShopAsync(withBankAccount: false);
        await _shop.Database.ExecuteAsync("UPDATE products SET is_online = true");
        await _shop.SetAsync("web-reviews", true);
        var product = (await _shop.GetAsync<List<ProductResponse>>("/api/products")).Single();
        (_product, _slug) = (product.Id, product.Slug!);
    }

    public ValueTask DisposeAsync() => _shop.DisposeAsync();

    [Fact]
    public async Task Whoever_has_the_product_writes_and_the_shop_reads_it_first()
    {
        var order = await _shop.PlaceOkAsync(100_000, [(_book, 1)], "Pickup");
        // Not before the goods are there.
        Assert.Empty((await _shop.TrackAsync(order)).ToReview);
        Assert.Equal("not_bought", (await WriteAsync(order.Token)).ErrorCode);
        await HandOverAsync(order);
        Assert.Equal((_product, null), Assert.Single((await _shop.TrackAsync(order)).ToReview) is var one ? (one.ProductId, one.Rating) : default);

        foreach (var (rating, name) in new[] { (0, "Lan"), (6, "Lan"), (5, "") })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await WriteAsync(order.Token, rating, name: name)).Status);
        }

        Assert.Equal("not_bought", (await PostAsync("/api/web-shop/reviews", new { order.Token, productId = Guid.NewGuid(), rating = 5, name = "Lan" })).ErrorCode);
        Assert.Equal(HttpStatusCode.NoContent, (await WriteAsync(order.Token, 4, "Good <b>paper</b>")).Status);
        Assert.Equal((0, false), await ShownAsync());
        var waiting = Assert.Single(await ToReadAsync());
        Assert.Equal((4, "Good <b>paper</b>", "Lan", "Waiting"), (waiting.Rating, waiting.Text, waiting.Name, waiting.Status));

        // The customer changes the words while somebody reads the old ones.
        Assert.Equal(HttpStatusCode.NoContent, (await WriteAsync(order.Token, 5, "Very good")).Status);
        Assert.Equal("review_changed", (await DecideAsync(waiting.Id, true, waiting.Text)).ErrorCode);
        Assert.Equal(HttpStatusCode.NoContent, (await DecideAsync(waiting.Id, true, "Very good")).Status);
        Assert.Equal((1, true), await ShownAsync());
        Assert.Empty(await ToReadAsync());

        // The average counts what is approved. Sending the same words again changes nothing, and other ones wait again.
        var second = await _shop.PlaceOkAsync(100_000, [(_book, 1)], "Pickup");
        await HandOverAsync(second);
        await WriteAsync(second.Token, 4);
        await DecideAsync((await ToReadAsync()).Single().Id, true, null);
        await WriteAsync(second.Token, 4);
        var shown = await _shop.GetAsync<ReviewsResponse>($"/api/web-shop/reviews?product={_product}");
        Assert.Equal((4.5m, 2, 2), (shown.Average, shown.Count, shown.Reviews.Count));
        Assert.Equal("4.5", (await _shop.GetAsync<JsonElement>("/api/web-shop/products")).GetProperty("products")[0].GetProperty("rating").GetProperty("average").GetString());
        await WriteAsync(second.Token, 1, "Changed my mind");
        Assert.Equal((1, true), await ShownAsync());

        // Whoever asks to be forgotten takes the words and the name along. The stars stay.
        await _shop.Owner.ConfirmAsync();
        Assert.True((await _shop.PostAsync($"/api/online-orders/{order.Id}/remove-contact", new { })).Status < HttpStatusCode.BadRequest);
        shown = await _shop.GetAsync<ReviewsResponse>($"/api/web-shop/reviews?product={_product}");
        Assert.Equal((5, null, ""), Assert.Single(shown.Reviews) is var left ? (left.Rating, left.Text, left.Name) : default);

        // Turned off, nobody sees or writes any.
        await _shop.SetAsync("web-reviews", false);
        Assert.Equal((0, false), await ShownAsync());
        Assert.Equal("reviews_off", (await WriteAsync(second.Token)).ErrorCode);
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task Strangers_and_whoever_brought_it_back_do_not_write()
    {
        var order = await _shop.PlaceOkAsync(100_000, [(_book, 1)], "Pickup", phone: "0912345678");
        await HandOverAsync(order);
        Assert.Equal(HttpStatusCode.NotFound, (await WriteAsync(WebShopClient.NewToken())).Status);
        // The label of a parcel shows the number and the phone number, so this link can only look.
        var found = WebShopClient.NewToken();
        var number = (await _shop.TrackAsync(order)).Number;
        Assert.True((await PostAsync("/api/web-shop/orders/find", new { number, phone = "0912345678", trackingToken = found })).Status < HttpStatusCode.BadRequest);
        Assert.Empty((await PostAsync("/api/web-shop/orders/track", new { token = found })).Read<TrackedOrderResponse>().ToReview);
        Assert.Equal(HttpStatusCode.NotFound, (await WriteAsync(found)).Status);

        var back = await _shop.ReturnPartAsync(await _shop.GetOrderAsync(order), 1);
        Assert.True(back.Status < HttpStatusCode.BadRequest, back.Body);
        Assert.Equal("not_bought", (await WriteAsync(order.Token)).ErrorCode);
        var cashier = (await _shop.AddStaffAsync([Permission.Sell])).Client;
        Assert.Equal(HttpStatusCode.Forbidden, (await cashier.SendAsync(HttpMethod.Get, "/api/reviews")).Status);
    }

    /// <summary>A second tap on the button is the same review.</summary>
    [Fact]
    public async Task Two_reviews_at_the_same_moment_are_one()
    {
        var order = await _shop.PlaceOkAsync(100_000, [(_book, 1)], "Pickup");
        await HandOverAsync(order);
        var replies = await _shop.Database.OverlapAsync("LOCK TABLE product_reviews IN ACCESS EXCLUSIVE MODE", () => WriteAsync(order.Token), () => WriteAsync(order.Token));
        Assert.All(replies, r => Assert.Equal(HttpStatusCode.NoContent, r.Status));
        Assert.Single(await ToReadAsync());
    }

    private async Task HandOverAsync(WebOrder order) => Assert.Equal(HttpStatusCode.OK, (await _shop.PostAsync($"/api/online-orders/{order.Id}/hand-over", new { expectedAmount = 100_000 })).Status);

    private Task<Reply> PostAsync(string path, object body) => _shop.Factory.CreateBrowser().SendAsync(HttpMethod.Post, path, body);

    private Task<Reply> WriteAsync(string token, int rating = 5, string? text = null, string name = "Lan") => PostAsync("/api/web-shop/reviews", new { token, productId = _product, rating, text, name });

    private Task<List<ReviewToRead>> ToReadAsync() => _shop.GetAsync<List<ReviewToRead>>("/api/reviews?waiting=true");

    private Task<Reply> DecideAsync(Guid id, bool isApproved, string? text) => _shop.PostAsync($"/api/reviews/{id}/decide", new { isApproved, text });

    private async Task<(int Count, bool HasRating)> ShownAsync() =>
        ((await _shop.GetAsync<ReviewsResponse>($"/api/web-shop/reviews?product={_product}")).Count, (await _shop.GetAsync<JsonElement>($"/api/web-shop/products/{_slug}")).GetProperty("rating").ValueKind != JsonValueKind.Null);
}
