using System.Net;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Orders.Application.Online;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.IntegrationTests.Online;

public sealed class BotLimitTests
{
    [Fact]
    public async Task Every_endpoint_without_a_sign_in_has_a_limit_and_reaching_it_gets_a_clear_answer()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var factory = new ShopFactory(database.ConnectionString)
        {
            Settings = new() { ["RateLimits:Guess"] = "3", ["RateLimits:SignIn"] = "2" },
        };
        var visitor = factory.CreateBrowser();
        var open = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<IAllowAnonymous>() is not null && e.Metadata.GetMetadata<EnableRateLimitingAttribute>() is null)
            .Select(e => e.RoutePattern.RawText);
        // Signing out only removes a cookie.
        Assert.Equal(["/api/auth/sign-out", "/api/health"], open);

        Task<Reply> FindAsync() => visitor.SendAsync(HttpMethod.Post, "/api/web-shop/orders/find", new { number = "W-1", phone = "0912345678" });
        for (var i = 0; i < 3; i++)
        {
            Assert.NotEqual(HttpStatusCode.TooManyRequests, (await FindAsync()).Status);
        }

        var stopped = await FindAsync();
        Assert.Equal((HttpStatusCode.TooManyRequests, "too_many_requests"), (stopped.Status, stopped.ErrorCode));
        // Other limits are not used up.
        Assert.Equal("sign_in_failed", (await visitor.SignInAsync("a@example.test", "x")).ErrorCode);
    }

    /// <summary>Anyone can send this header, so only a proxy that is named may.</summary>
    [Theory]
    [InlineData(null, true)]
    [InlineData("203.0.113.7", true)]
    [InlineData("127.0.0.1", false)]
    public async Task Nobody_gets_a_new_limit_by_claiming_another_address(string? proxy, bool isStopped)
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var factory = new ShopFactory(database.ConnectionString)
        {
            Settings = new() { ["RateLimits:Guess"] = "2", ["Shop:TrustedProxies:0"] = proxy ?? "" },
        };
        factory.UseKestrel(0);
        factory.StartServer();
        using var visitor = new HttpClient { BaseAddress = factory.ClientOptions.BaseAddress };
        var last = HttpStatusCode.OK;
        for (var i = 0; i < 4; i++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/web-shop/orders/find")
            {
                Content = System.Net.Http.Json.JsonContent.Create(new { number = "W-1", phone = "0912345678" }),
            };
            request.Headers.Add("X-Forwarded-For", $"198.51.100.{i}");
            last = (await visitor.SendAsync(request)).StatusCode;
        }

        Assert.Equal(isStopped, last == HttpStatusCode.TooManyRequests);
    }

    /// <summary>The standard check value of this checksum, and a code with every part in its place.</summary>
    [Fact]
    public void The_code_for_banking_apps_follows_the_format()
    {
        var code = VietQr.Create("970403", "0011012345678", 180_000, "VND", "W000123")!;
        // The till makes the same text itself, in web/src/shared/lib/viet-qr.ts, and its test has the same text.
        Assert.Equal("00020101021238570010A00000072701270006970403011300110123456780208QRIBFTTA530370454061800005802VN62110807W0001236304C572", code);
        Assert.Null(VietQr.Create(null, "1", 1, "VND", "x"));
        Assert.Null(VietQr.Create("970403", "1", 1, "USD", "x"));
    }
}
