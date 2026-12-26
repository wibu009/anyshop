using AnyShop.CarrierSimulator;
using Microsoft.AspNetCore.Builder;

namespace AnyShop.IntegrationTests.Online;

/// <summary>The simulated carriers, reachable over HTTP like the real ones.</summary>
internal sealed class CarrierServer : IAsyncDisposable
{
    private WebApplication _app = null!;

    public Simulator Simulator { get; } = new();
    public SimulatedInvoices Invoices { get; } = new();
    public SimulatedMarkets Markets { get; } = new();
    public Dictionary<string, string> Settings { get; private set; } = [];

    public static async Task<CarrierServer> StartAsync()
    {
        var server = new CarrierServer();
        server._app = SimulatorApp.Build(["--urls", "http://127.0.0.1:0", "--Logging:LogLevel:Default", "None"], server.Simulator, server.Invoices, server.Markets);
        await server._app.StartAsync();
        server.Settings = new() { ["Carriers:Simulator"] = server._app.Urls.Single(), ["Invoices:Simulator"] = server._app.Urls.Single(), ["Marketplaces:Simulator"] = server._app.Urls.Single() };
        return server;
    }

    public ValueTask DisposeAsync() => _app.DisposeAsync();
}
