using System.Security.Cryptography;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.VnpaySimulator;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;

namespace AnyShop.IntegrationTests.Payments;

/// <summary>The simulated gateway, reachable over HTTP like the real one.</summary>
internal sealed class VnpayServer : IAsyncDisposable
{
    private WebApplication _app = null!;

    public Simulator Simulator { get; } = new();
    public Uri Address { get; private set; } = null!;

    /// <summary>What a server needs to use it, with a key for secrets of its own.</summary>
    public Dictionary<string, string> Settings => new()
    {
        ["Gateways:Vnpay:Simulator"] = Address.ToString(), ["Secrets:Key"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
    };

    public static async Task<VnpayServer> StartAsync()
    {
        var server = new VnpayServer();
        // The tests carry the messages to the shop themselves, so they decide when and how often.
        server._app = SimulatorApp.Build(["--urls", "http://127.0.0.1:0"], notifyAt: null, server.Simulator);
        server._app.Logger.LogDebug("Started for a test");
        await server._app.StartAsync();
        server.Address = new Uri(server._app.Urls.Single());
        return server;
    }

    public ValueTask DisposeAsync() => _app.DisposeAsync();
}
