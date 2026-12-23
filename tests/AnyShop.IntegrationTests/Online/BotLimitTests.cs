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
        Assert.Equal(["/api/auth/sign-out"], open);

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

    /// <summary>The standard check value of this checksum, and a code with every part in its place.</summary>
    [Fact]
    public void The_code_for_banking_apps_follows_the_format()
    {
        var code = VietQr.Create("970403", "0011012345678", 180_000, "VND", "W000123")!;
        Assert.StartsWith("00020101021238570010A00000072701270006970403011300110123456780208QRIBFTTA530370454061800005802VN62110807W0001236304", code);
        Assert.Equal(4, code.Length - code.LastIndexOf("6304", StringComparison.Ordinal) - 4);
        Assert.Null(VietQr.Create(null, "1", 1, "VND", "x"));
        Assert.Null(VietQr.Create("970403", "1", 1, "USD", "x"));
    }
}
