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
            Add(RateLimits.Order, Limit("Order", 10));
            Add(RateLimits.Guess, Limit("Guess", 10));
            Add(RateLimits.SignIn, Limit("SignIn", 30));
            Add(RateLimits.Gateway, Limit("Gateway", 600));
            options.OnRejected = async (context, _) =>
            {
                context.HttpContext.Response.Headers.RetryAfter = "60";
                await ApiResults.Problem(StatusCodes.Status429TooManyRequests, "too_many_requests", "That was a lot at once. Wait a minute and try again.").ExecuteAsync(context.HttpContext);
            };

            void Add(string policy, int perMinute) => options.AddPolicy(policy, context => RateLimitPartition.GetSlidingWindowLimiter(
                PartitionOf(context.Connection.RemoteIpAddress), _ => new SlidingWindowRateLimiterOptions
                {
                    PermitLimit = perMinute, Window = TimeSpan.FromMinutes(1), SegmentsPerWindow = 6,
                }));
        });

        // Behind a reverse proxy, every request seems to come from the proxy. Only a proxy that is named here is believed
        // when it says who really asks, because anyone can send that header.
        var proxies = (configuration.GetSection("Shop:TrustedProxies").Get<string[]>() ?? []).Where(p => p.Length > 0).ToList();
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
                options.KnownProxies.Add(IPAddress.Parse(proxy));
            }
        });
        return services;
    }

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
