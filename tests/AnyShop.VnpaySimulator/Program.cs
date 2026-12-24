namespace AnyShop.VnpaySimulator;

/// <summary>Plays the payment gateway VNPAY for local development. See "Pay online" in the README.</summary>
internal static class SimulatorProgram
{
    private static Task Main(string[] args)
    {
        var notifyAt = Environment.GetEnvironmentVariable("SIMULATOR_NOTIFY") ?? "http://localhost:5080/api/gateways/vnpay/notify";
        return SimulatorApp.Build(args, new Uri(notifyAt)).RunAsync();
    }
}
