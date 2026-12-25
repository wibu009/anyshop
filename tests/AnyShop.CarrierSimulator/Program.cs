namespace AnyShop.CarrierSimulator;

/// <summary>Plays the carriers GHN and GHTK, and the invoices of Viettel, for local development. See "Send with a carrier" in the README.</summary>
internal static class SimulatorProgram
{
    private static Task Main(string[] args) => SimulatorApp.Build(args).RunAsync();
}
