using System.Net;
using System.Threading.RateLimiting;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using Microsoft.AspNetCore.HttpOverrides;

namespace AnyShop.Api.Extensions;

/// <summary>Limits for requests without an account (docs/SECURITY.md, "AI workers and bots").</summary>
internal static class RateLimitExtensions
{
    public static IServiceCollection AddRateLimits(this IServiceCollection services, IConfiguration configuration)
    {
        // Requests a minute from one address. A shop with special needs can change them on the server.
        int Limit(string name, int normal) => configuration.GetValue($"RateLimits:{name}", normal);
        services.AddRateLimiter(options =>
        {
            Add(RateLimits.Read, Limit("Read", 240));
            Add(RateLimits.Picture, Limit("Picture", 1200));
            Add(RateLimits.PageHead, Limit("PageHead", 1200), VisitorOfPage);
            Add(RateLimits.Order, Limit("Order", 10));
            Add(RateLimits.Guess, Limit("Guess", 10));
            Add(RateLimits.Table, Limit("Table", 120));
            Add(RateLimits.TableAnswer, Limit("TableAnswer", 600));
            Add(RateLimits.SignIn, Limit("SignIn", 30));
            Add(RateLimits.Gateway, Limit("Gateway", 600));
            options.OnRejected = async (context, _) =>
            {
                context.HttpContext.Response.Headers.RetryAfter = "60";
                await ApiResults.Problem(StatusCodes.Status429TooManyRequests, "too_many_requests", "That was a lot at once. Wait a minute and try again.").ExecuteAsync(context.HttpContext);
            };

            void Add(string policy, int perMinute, Func<HttpContext, IPAddress?>? visitor = null) => options.AddPolicy(policy, context => RateLimitPartition.GetSlidingWindowLimiter(
                PartitionOf(visitor?.Invoke(context) ?? context.Connection.RemoteIpAddress), _ => new SlidingWindowRateLimiterOptions
                {
                    PermitLimit = perMinute, Window = TimeSpan.FromMinutes(1), SegmentsPerWindow = 6,
                }));
        });

        // Behind a reverse proxy, every request seems to come from the proxy. Only a proxy that is named here is believed
        // when it says who really asks, because anyone can send that header.
        // One after another (Shop:TrustedProxies:0), or all in one text with commas.
        var section = configuration.GetSection("Shop:TrustedProxies");
        var proxies = (section.Get<string[]>() ?? []).Append(section.Value ?? "").SelectMany(p => p.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)).Distinct().ToList();
        if (proxies.Find(p => !IPAddress.TryParse(p, out _) && !System.Net.IPNetwork.TryParse(p, out _)) is { } wrong)
        {
            throw new InvalidOperationException($"Shop:TrustedProxies needs addresses such as 10.0.0.9, or networks such as 10.0.0.0/24, not \"{wrong}\".");
        }

        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
            if (proxies.Count == 0)
            {
                // Two empty lists would mean that everyone is believed.
                options.ForwardedHeaders = ForwardedHeaders.None;
                return;
            }

            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            foreach (var proxy in proxies)
            {
                if (IPAddress.TryParse(proxy, out var address))
                {
                    options.KnownProxies.Add(address);
                }
                else
                {
                    options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(proxy));
                }
            }
        });
        return services;
    }

    /// <summary>
    /// The web server asks what a page is about before it sends the page, and says in a header for whom. Somebody who asks
    /// from outside has another address than this server, so their header does not count.
    /// </summary>
    private static IPAddress? VisitorOfPage(HttpContext context) =>
        context.Connection.RemoteIpAddress is { } sender && IPAddress.IsLoopback(sender) && IPAddress.TryParse(context.Request.Headers["X-Page-Visitor"].ToString(), out var visitor) ? visitor : null;

    /// <summary>One customer with IPv6 can use any number of addresses, but only in one network.</summary>
    private static string PartitionOf(IPAddress? address)
    {
        if (address is null)
        {
            return "unknown";
        }

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        var bytes = address.GetAddressBytes();
        return bytes.Length == 4 ? address.ToString() : Convert.ToHexString(bytes, 0, 8);
    }
}
