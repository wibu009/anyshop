namespace AnyShop.Modules.Payments.Contracts;

/// <summary>Work with a gateway that happens after the transaction. The orders module does it, because the order changes too.</summary>
public static class GatewayWork
{
    /// <summary>Ask what became of a payment.</summary>
    public const string Payment = "gateway-payment";

    /// <summary>Send a refund, and ask about it until it is clear.</summary>
    public const string Refund = "gateway-refund";
}
