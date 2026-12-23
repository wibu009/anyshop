using System.Net;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Catalog.Application.ProductTypes;
using AnyShop.Modules.Catalog.Application.Products;

namespace AnyShop.IntegrationTests.Catalog;

public sealed class CatalogTests(Shop shop) : IClassFixture<Shop>
{
    [Fact]
    public async Task Attribute_values_are_checked_against_the_product_type()
    {
        var type = await shop.AddTypeAsync("comic", new
        {
            name = "Comic",
            attributes = new object[]
            {
                new { key = "a1", name = "Author", kind = "Text", required = true },
                new { key = "a2", name = "Pages", kind = "Number", required = false },
                new { key = "a3", name = "Signed", kind = "YesNo", required = false },
                new { key = "a4", name = "Cover", kind = "Choice", required = true, choices = new[] { "Hard", "Soft" } },
            },
        });
        Assert.Equal("Quantity", type.TrackingMode);

        Task<Reply> CreateAsync(object attributes) => shop.PostAsync("/api/products", new
        {
            productTypeId = type.Id, name = "Tintin", sku = $"C-{Guid.NewGuid():N}", price = 10_000, attributes,
        });

        var wrong = await CreateAsync(new { a2 = "many", a3 = "maybe", a4 = "Paper", a9 = "?" });
        Assert.Equal(HttpStatusCode.BadRequest, wrong.Status);
        foreach (var key in new[] { "a1", "a2", "a3", "a4", "a9" })
        {
            Assert.Contains($"\"attributes.{key}\"", wrong.Body);
        }

        var right = await CreateAsync(new { a1 = " Hergé ", a2 = "62.5", a3 = true, a4 = "Hard" });
        Assert.Equal(HttpStatusCode.Created, right.Status);
        var saved = (await shop.GetAsync<List<ProductResponse>>("/api/products")).Single(p => p.ProductTypeId == type.Id);
        Assert.Equal("""{"a1":"Hergé","a2":62.5,"a3":true,"a4":"Hard"}""",
            System.Text.RegularExpressions.Regex.Unescape(saved.Attributes.ToJsonString()));
    }

    [Theory]
    [InlineData("\\ud800")]
    [InlineData("\\u0000")]
    public async Task Text_that_cannot_be_stored_is_a_mistake_and_not_an_error(string text)
    {
        var typeId = (await shop.GetAsync<List<ProductTypeResponse>>("/api/product-types")).Single(t => t.Key == "book").Id;
        var body = $$"""{"productTypeId":"{{typeId}}","name":"Dune","sku":"U-1","price":1,"attributes":{"a1":"{{text}}"} }""";
        using var response = await shop.Owner.PostAsync(
            "/api/products", new StringContent(body, System.Text.Encoding.UTF8, "application/json"), TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_sku_is_unique_even_when_two_requests_race()
    {
        var typeId = (await shop.GetAsync<List<ProductTypeResponse>>("/api/product-types")).Single(t => t.Name == "Book").Id;
        var replies = await Task.WhenAll(Enumerable.Range(0, 6).Select(i => shop.PostAsync("/api/products", new
        {
            productTypeId = typeId, name = $"Copy {i}", sku = i % 2 == 0 ? "same-sku" : "SAME-SKU ", price = 1, attributes = new { a1 = "X" },
        })));

        Assert.Single(replies, r => r.Status == HttpStatusCode.Created);
        Assert.Equal(5, replies.Count(r => r.Status == HttpStatusCode.BadRequest && r.Body.Contains("already in use")));
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("0.5")]
    [InlineData("80.000")]
    [InlineData("80,000")]
    [InlineData("100000000001")]
    [InlineData("abc")]
    [InlineData(null)]
    public async Task Impossible_prices_are_rejected(string? price)
    {
        var typeId = (await shop.GetAsync<List<ProductTypeResponse>>("/api/product-types")).Single(t => t.Name == "Book").Id;
        var reply = await shop.PostAsync("/api/products", new
        {
            productTypeId = typeId, name = "Dune", sku = $"P-{Guid.NewGuid():N}", price, attributes = new { a1 = "X" },
        });
        Assert.Equal(HttpStatusCode.BadRequest, reply.Status);
        Assert.Equal("invalid_input", reply.ErrorCode);
    }
}
